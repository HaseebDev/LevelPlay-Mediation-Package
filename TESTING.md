# Verify mediation

Run the Editor tests in `Assets/AutechLevelPlayTests` from the development repository. Its importer tests use the repository’s `Samples~/Prefabs` path. Check new and previously serialized bootstrap settings, one-time prefab import, consent layout on rotation, segment flags, duplicate rewards and Remove Ads persistence.

In a game, test first launch, withdrawal, reopening Privacy Choices, scene reload, no fill, failed show, late reward and duplicate callbacks. Check one gameplay grant per eligible show. When analytics is enabled, confirm a single reward event and a single impression forwarding route.

Follow the [device checks](README.md#testing) for each target platform. Verify adapter initialization, ATT where applicable, ad display and callbacks independently of Editor simulations.
