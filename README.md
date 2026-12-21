# Superbloom-testtask
Treasure Hunt mini-game in Unity

## Architecture

The project targets Unity 6.3 LTS (6000.3.1f1), VContainer, UniTask, uGUI and TextMeshPro.

### Startup and configuration

`GameLifetimeScope` wires the dependencies for one scene. Its only entry point, `GameBootstrap`, awaits `GameConfigStorage.InitializeAsync(token)` before starting `GameStateMachine`. VContainer passes the asset directly to the local provider via `WithParameter`. Only one initialization can run at a time.

Bootstrap offers a manual retry only for `TimeoutException`. Each click starts one new attempt. The local provider performs no network requests, so this path is exercised with a test provider. Missing or invalid local assets require a configuration fix. Cancelling startup stops the retry loop and prevents late failures from reopening the error screen.

`IGameConfigProvider.LoadAsync(token)` returns a validated `GameConfig`. The local provider reads a ScriptableObject. A future remote provider could map server data to the same type. The storage publishes a single immutable snapshot after successful validation and a cancellation check. Gameplay reads it through `IGameConfigStorage` when entering play. Changes to the source take effect in the next session.

The runtime accepts any non-empty set of distinct, defined reward types with valid amounts. An Edit Mode test checks that the shipped asset includes Coins and Gems.

A future remote provider must pass the cancellation token to the network request and enforce a timeout. Storage discards late results after cancellation, but a retry must wait for the pending load to finish. If the provider ignores cancellation and never returns, initialization stays blocked.

### Game flow

The state machine subscribes to events from three states. States have no dependency on the machine or on each other.

| State | Event | Next state |
| --- | --- | --- |
| Idle | StartRequested | Playing |
| Playing | RoundFinished(outcome) | Result |
| Result | RestartRequested | Playing |

`RoundModel` owns the chest states, remaining attempts and outcome. `RoundFactory` selects one winning chest and generates one reward when it creates a round. Only a completed miss costs an attempt. A win credits the session wallet once before the result screen opens. The UI displays all configured balances throughout the session.

`PlayingState` reads the duration once per round. Its `AsyncDelay` delegate uses scaled Unity time in play and lets tests complete delays in any order. It ignores invalid selections before cancelling any work. Switching chests closes the previous chest immediately and starts a fresh delay. After awaiting, only the current operation may resolve the opening. The identity check and resolution run together on the Unity main thread. On exit, the state unsubscribes from input, invalidates the operation and cancels it. Each operation disposes its own token source without clearing a newer operation.

#### Why select the winning chest up front?

Choosing the winner in `RoundFactory` keeps randomness out of `RoundModel`. Given the same initial conditions and player actions, the round always produces the same result. This makes failures easy to reproduce in tests and lets us identify the winning chest even after a loss.

We could instead roll for a win on each completed opening with probability `1 / remaining chests`, counting the selected chest among those remaining. This gives the same win distribution, but requires tracking how many chests remain and supplying randomness during play. Cancelled openings would have to skip the roll entirely.

### Rewards and balances

`RewardGenerator.Generate(GameConfig)` uses validated ranges. It picks a configured type uniformly and includes both amount limits. The `Reward` constructor also checks the type so callers outside the generator cannot create unknown currencies. The `Enum.IsDefined(Type, object)` overload boxes the enum. We accept that cost once per round and would revisit it if profiling showed a bottleneck.

A completed `RoundOutcome` carries a nullable reward. A win requires a valid reward. A loss carries `null`. The UI reads totals and subscribes to `BalanceChanged` through `IReadOnlyWallet`. The gameplay layer credits the same `Wallet` instance.

### Passive View MVP

A single `GamePresenter` binds `IReadOnlyRoundModel` and `IReadOnlyWallet` to `IGameView`. Before loading configuration, `GameBootstrap` calls `GamePresenter.Initialize()` to display balances for every `RewardType` and subscribe to wallet updates once. The view owns the loading error messages. Each chest reports its ID and state, so the presenter updates just that tile. Showing a result or replacing the round detaches old subscriptions. The uGUI view forwards clicks and renders values without access to gameplay commands. Edit Mode tests use `FakeGameView` to observe those same values.

### Tests

Edit Mode tests cover round rules, wallet balances, configuration validation and cancellation. The key regression case is A → B → A with delayed cancellation of the first A. Only the last A may resolve. Other cases include repeated clicks, leaving play during a delay and winning on the last attempt.

Play Mode tests load the Game scene and exercise chest selection, cancellation, input after a win or loss, callback replacement and currency item reuse. The selection test expects at least two chests and a nonzero opening duration. Run both suites in the Unity Test Runner.
