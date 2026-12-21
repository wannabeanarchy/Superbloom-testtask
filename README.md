# Treasure Hunt

Open chests one at a time to find the treasure before your attempts run out. Select a different chest during opening to switch targets for free. Only a completed miss costs an attempt. A win adds Coins or Gems to your session balance.

## Getting started

1. Install Unity 6.3 LTS (`6000.3.1f1`) through Unity Hub, with build support for your target platform. Install Git and make sure Unity can find it on your PATH.
2. Run `git clone https://github.com/wannabeanarchy/Superbloom-testtask.git` and add the cloned project folder to Unity Hub.
3. Open the project and wait for Package Manager to restore dependencies. The first import requires network access. The manifest pins UniTask 2.5.10 and VContainer 1.17.0 via Git.
4. Open [Game.unity](Assets/Scenes/Game.unity), enter Play Mode and click **Start Game**. After a win or loss, click **Play Again**.

### Build a player

Open **File → Build Profiles**, select the target platform and switch to it if needed. Confirm that `Assets/Scenes/Game.unity` is enabled and first in the scene list. Choose **Build and Run** and select an output folder outside the project. The project includes one gameplay scene.

### Run the tests

Open **Window → General → Test Runner**. Choose **EditMode** and click **Run All**, then repeat for **PlayMode**. Use the shipped configuration for the scene tests.

## Configuration

Select [GameConfig.asset](Assets/ScriptableObjects/GameConfig.asset) in the Inspector before entering Play Mode. Restart Play Mode to apply changes.

| Setting | Default | Meaning |
| --- | --- | --- |
| Chest Count | 9 | Closed chests per round |
| Max Attempts | 3 | Completed misses allowed |
| Opening Duration | 2 | Seconds of scaled game time per opening |
| Coins | 10–100 | Inclusive reward range |
| Gems | 1–10 | Inclusive reward range |

When attempts equal or exceed the chest count, opening every available chest guarantees a win. To add a currency, extend `RewardType` and add its range to the asset. The wallet UI creates a counter for each enum value.

## Architecture

```mermaid
flowchart TD
    Bootstrap[GameBootstrap] --> Storage[GameConfigStorage]
    Storage --> Provider[IGameConfigProvider]
    Bootstrap --> Machine[GameStateMachine]
    Machine --> Idle[IdleState]
    Machine --> Playing[PlayingState]
    Machine --> Result[ResultState]
    Playing --> Factory[RoundFactory]
    Factory --> Generator[RewardGenerator]
    Factory -->|creates| Round[RoundModel]
    Playing -->|opens and resolves| Round
    Playing -->|credits| Wallet
    Idle --> Presenter[GamePresenter]
    Playing --> Presenter
    Result --> Presenter
    Presenter -->|reads| Round
    Presenter -->|reads| Wallet
    Presenter --> View[IGameView]
```

### Startup and configuration

`GameLifetimeScope` wires the dependencies for one scene. Its only entry point, `GameBootstrap`, awaits `GameConfigStorage.InitializeAsync(token)` before starting `GameStateMachine`. VContainer passes the asset directly to the local provider via `WithParameter`. Only one initialization can run at a time.

Bootstrap offers a manual retry only for `TimeoutException`. Each click starts one new attempt. The local provider performs no network requests, so this path is exercised with a test provider. Missing or invalid local assets require a configuration fix. Cancelling startup stops the retry loop and prevents late failures from reopening the error screen.

`IGameConfigProvider.LoadAsync(token)` returns a validated `GameConfig`. The local provider reads a ScriptableObject. A future remote provider could map server data to the same type. `GameConfig` converts seconds to a positive `TimeSpan` during validation. The storage publishes a single immutable snapshot after successful validation and a cancellation check. Gameplay reads it through `IGameConfigStorage` when entering play. Changes to the source take effect in the next session.

The runtime accepts any non-empty set of distinct, defined reward types with valid amounts. An Edit Mode test checks that the shipped asset includes Coins and Gems.

A future remote provider must pass the cancellation token to the network request and enforce a timeout. Storage discards late results after cancellation, but a retry must wait for the pending load to finish. If the provider ignores cancellation and never returns, initialization stays blocked.

### Game flow

The state machine subscribes to events from three states. States have no dependency on the machine or on each other.

| State | Event | Next state |
| --- | --- | --- |
| Idle | StartRequested | Playing |
| Playing | RoundFinished(outcome) | Result |
| Result | RestartRequested | Playing |

`RoundModel` owns the chest states, remaining attempts and outcome. `RoundFactory` selects one winning chest and generates one reward when it creates a round. Only a completed miss costs an attempt. A win credits the session wallet once before the result screen opens. The UI displays all currency balances throughout the session.

`PlayingState` reads the duration once per round. The injected `AsyncDelay` uses one scaled Unity clock for both the bottom-up fill and completion. Each progress callback checks the active cancellation source before updating the view. Changing chest state clears its fill. Tests can deliver progress and completion in any order. It ignores invalid selections before cancelling any work. Switching chests closes the previous chest immediately and starts a fresh delay. After awaiting, only the current operation may resolve the opening. The identity check and resolution run together on the Unity main thread. On exit, the state detaches input and round display handlers before cancelling the delay and rolling back the model. This prevents a final state notification from reaching buttons that Unity has already destroyed during scene unload. Each operation disposes its own token source without clearing a newer operation.

#### Why select the winning chest up front?

Choosing the winner in `RoundFactory` keeps randomness out of `RoundModel`. Given the same initial conditions and player actions, the round always produces the same result. This makes failures easy to reproduce in tests and lets us identify the winning chest even after a loss.

We could instead roll for a win on each completed opening with probability `1 / remaining chests`, counting the selected chest among those remaining. This gives the same win distribution, but requires tracking how many chests remain and supplying randomness during play. Cancelled openings would have to skip the roll entirely.

### Rewards and balances

`RewardGenerator.Generate(GameConfig)` uses validated ranges. It picks a configured type uniformly and includes both amount limits. The `Reward` constructor also checks the type so callers outside the generator cannot create unknown currencies. The `Enum.IsDefined(Type, object)` overload boxes the enum. We accept that cost once per round and would revisit it if profiling showed a bottleneck.

A completed `RoundOutcome` carries a nullable reward. A win requires a valid reward. A loss carries `null`. The UI reads totals and subscribes to `BalanceChanged` through `IReadOnlyWallet`. The gameplay layer credits the same `Wallet` instance.

### Passive View MVP

A single `GamePresenter` binds `IReadOnlyRoundModel` and `IReadOnlyWallet` to `IGameView`. Before loading configuration, `GameBootstrap` calls `GamePresenter.Initialize()` to display balances for every `RewardType` and subscribe to wallet updates once. The view owns the loading error messages. Each chest reports its ID and state, so the presenter updates just that tile. `PlayingState` calls `BindRound` on entry and `UnbindRound` on exit, before cancelling the opening. Rebinding and disposal also detach old subscriptions. The uGUI view forwards clicks and renders values without access to gameplay commands. Edit Mode tests use `FakeGameView` to observe those same values.

### Test coverage

Edit Mode tests cover round rules, wallet balances, configuration validation and cancellation. The key regression case is A → B → A with delayed cancellation of the first A. Only the last A may resolve. Other cases include repeated clicks, leaving play during a delay and winning on the last attempt.

Play Mode tests load the Game scene and exercise chest selection, cancellation, input after a win or loss, callback replacement, currency item reuse and reloading the scene during an active opening. The selection test expects at least two chests and a nonzero opening duration. Run both suites in the Unity Test Runner.

## Limitations and next steps

- Balances live in memory across rounds and reset when the scene reloads. Persistent accounts would require a separate storage policy.
- The board scrolls vertically in three columns. For a wider range of devices I would adapt the column count and verify readability on physical phones.
- Labels use English strings and currency enum names. A localized version would need display names separate from the identifiers.
