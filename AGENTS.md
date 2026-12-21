# Treasure Hunt development guidelines

## Collaboration and decisions

Viktorija has the final say on architecture, gameplay, dependencies and scope.

- Write code, comments and repository documentation in English.
- For questions and reviews, explain the issue without editing files unless Viktorija asks for changes.
- Before changing an agreed design or adding a dependency, explain the problem with a concrete example, compare the trade-offs and wait for Viktorija's decision.
- Within an agreed task, handle implementation details, run checks and fix issues independently. Revisit settled decisions only when new evidence warrants it.
- Explain concerns and suggest how to verify them. When correcting your own mistake, identify the assumption that failed.

## Git and Unity files

- Check the working tree before editing. Preserve existing work and staged changes. Get Viktorija's approval before deleting or overwriting her changes.
- Stage only files relevant to the task. Review the staged diff before committing.
- Commit only when Viktorija asks. Push only when she explicitly requests a push.
- Change Unity project settings only when the task requires it. Let Unity generate files unless there is a specific reason to edit them manually.
- Keep tracked assets and their Unity `.meta` files together when adding, moving or deleting assets.

## C# coding standards

- Use `TreasureHunt` as the root namespace, for example `TreasureHunt.Gameplay`.
- Use Allman braces and explicit access modifiers where applicable.
- Use `PascalCase` for types, methods, properties and constants. Prefix interfaces with `I`, as in `IGameConfigProvider`.
- Use `_camelCase` for private fields and `camelCase` for parameters and local variables.
- Name events after what happened, for example `ChestSelected`, `RoundFinished` and `BalanceChanged`. Omit the `EventOn` prefix. Use `OnChestSelected` for a handler.
- Mark fields `readonly` when possible. Use `sealed` by default for concrete classes unless inheritance serves a clear purpose.
- Keep each change focused on one task. Separate unrelated refactoring. Use comments to explain non-obvious decisions.
- Choose the simplest design that meets the requirements. Introduce abstractions for a concrete responsibility, test case or required extension point. Use only code and assets that can be distributed with the project.

## Architecture and ownership

Target Unity 6.3 LTS with VContainer, UniTask, uGUI, TextMeshPro and Unity Test Framework.

- Use constructor injection for plain C# classes. Keep registrations in `GameLifetimeScope` and container lookups out of gameplay code.
- `GameBootstrap` is the sole entry point. It initializes `GameConfigStorage` before starting the state machine. Keep the source replaceable through `IGameConfigProvider`. Gameplay reads an immutable session snapshot through `IGameConfigStorage`.
- `GameStateMachine` listens to C# events and controls transitions between `IdleState`, `PlayingState` and `ResultState`. States have no references to each other or the machine. Pair subscriptions with unsubscriptions.
- `RoundModel` owns chest transitions, attempts and the outcome. Keep round rules synchronous and testable without a scene or real-time delays.
- `PlayingState` owns a fresh `CancellationTokenSource` per opening. Pass its token to the delay. Check operation identity immediately before applying the result. Invalidate and cancel active work on exit. Each operation disposes its own source without clearing a newer one.
- `Wallet` holds session balances. `GamePresenter` binds read-only models to `IGameView`. Views display data and forward input.

## Verification and documentation

- Add or update Edit Mode tests for gameplay changes. Check UI flows in Play Mode when available.
- For cancellation changes, cover A → B → A with delayed cancellation of the first A, repeated clicks and exiting `PlayingState`. Only the current opening may affect the round result.
- Report what changed, which checks ran and what remains unverified. Distinguish design review from executed tests.
- Keep the README aligned with the implementation. In AI usage, distinguish Codex's contributions from what Viktorija personally verified or changed.
- Stay within the agreed time budget. Document unfinished work and next steps in the README.
