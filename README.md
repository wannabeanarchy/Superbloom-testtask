# Treasure Hunt

Open chests one at a time to find the treasure before your attempts run out. Select a different chest during opening to switch targets for free. Only a completed miss costs an attempt. A win adds Coins or Gems to your session balance.

<img src="Docs/gameplay.png" width="360" alt="Treasure Hunt with the fifth chest opening and three attempts left">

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

`GameLifetimeScope` wires the scene through VContainer. `GameBootstrap` initializes the wallet display, loads a validated configuration and starts the state machine. Only timeouts offer a retry. Invalid local settings require an asset fix.

`GameConfig` converts seconds to a positive `TimeSpan` and copies reward ranges into an immutable session snapshot. To use remote settings, replace the local `IGameConfigProvider` in the scope. The new provider must enforce a timeout and pass cancellation to the request. Storage rejects late results but cannot stop a request that ignores cancellation.

### Game flow and design decisions

| State | Event | Next state |
| --- | --- | --- |
| Idle | StartRequested | Playing |
| Playing | RoundFinished(outcome) | Result |
| Result | RestartRequested | Playing |

**Separate states.** A single controller with an enum would require fewer classes. Separate states make each input subscription and its cleanup explicit. Only `PlayingState` owns asynchronous work during a round. The states signal transitions through events and have no references to each other.

**One winner per round.** `RoundFactory` selects the winning chest and generates a reward up front. This keeps `RoundModel` deterministic and makes failures easy to replay. Rolling with probability `1 / remaining chests` on each completed opening gives the same win distribution but requires randomness during play.

**Cancellation and progress.** When the player switches from A to B and back to A, the first and last operations share a chest ID. Each opening owns a fresh `CancellationTokenSource` so `PlayingState` can distinguish them. It invalidates the previous source before calling `Cancel()` and checks identity on every progress update and immediately before resolving the result. Each operation disposes its own source.

`ScaledDelay` uses the same Unity clock for the bottom-up fill and completion. Switching targets resets the previous fill immediately. An unexpected delay failure rolls the active chest back to closed without spending an attempt and propagates the exception. A network-backed version would also need player-facing feedback for recoverable errors.

### Rewards and presentation

`RewardGenerator` selects a configured currency uniformly and an amount within its inclusive range. A win credits the wallet once before showing the result. A loss carries a null reward.

`GamePresenter` binds read-only round and wallet models to `IGameView`. Each chest reports its ID and state so only that tile changes. `PlayingState` calls `BindRound` on entry and `UnbindRound` before cancelling on exit. This prevents a final state notification from reaching destroyed buttons during scene unload.

### Test coverage

Edit Mode tests use a controllable delay to deliver stale progress, cancellation and completion in any order, including A → B → A. They also cover configuration, round rules, wallet balances and both outcomes.

The Play Mode end-to-end test loads the Game scene, clicks through a round with the real timer and checks the result, wallet and board after **Play Again**. Either random outcome is valid. Other tests cover input, fill reset and reloading during an opening. UI waits use a real-time timeout.

## Limitations and next steps

- Balances live in memory across rounds and reset when the scene reloads. Persistent accounts would require a separate storage policy.
- The board scrolls vertically in three columns. For a wider range of devices I would adapt the column count and verify readability on physical phones.
- Labels use English strings and currency enum names. A localized version would need display names separate from the identifiers.

## AI usage

I used Codex as a pair programming tool throughout the assignment. I guided the architecture, evaluated implementation alternatives and reviewed the generated code. Codex generated implementation code for the game logic, configuration, rewards and UI, wrote automated tests and helped draft this README.

I made the final decisions on state ownership, configuration loading, MVP responsibilities and cancellation handling. For example, I chose to load configuration in the bootstrap and give a single presenter read-only access to the round and wallet. I also questioned whether we needed a separate object to identify each opening.

While reviewing the A → B → A scenario, I spotted a gap in the proposed API. Codex suggested that `ChestOpeningController` keep the `CancellationTokenSource` private and return only a `bool`. It also suggested that `PlayingState` verify which opening was still active before calling `ResolveOpening()`. I pointed out that the boolean only reported completion. It gave the caller no way to distinguish the first opening of A from the second.

The revised design gives `PlayingState` ownership of a fresh `CancellationTokenSource` for each opening. After the delay, it can compare the source for that specific opening with the active one immediately before applying the result.
