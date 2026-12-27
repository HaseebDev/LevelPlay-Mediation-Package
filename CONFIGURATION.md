# Configure mediation

Import TMP Essential Resources and add the imported LevelPlayBootstrap prefab to the first scene. Assign platform-specific app keys and unit IDs to the game’s instance. Match enabled formats and installed adapters to the dashboard. Keep production identifiers out of sample prefabs.

For AU-TECH games using the local form, enable **Use Local Consent** and **Show Consent Dialog**, leave both default choices unticked and expose Privacy Choices. Select regional asking according to the game’s policy. Review the [consent options and limitations](INSTALL.md#consent), including ATT and the dashboard rule needed to exclude Meta for declined users.

When analytics is present, it reads `LocalConsentManager.AnalyticsAllowed` separately from the advertising choice. Let the analytics wrapper subscribe to impressions. Keep the verified game reward callback independent of telemetry. Apply purchase-driven ad removal through `AdsManager.RemoveAds` and verify it survives scene reloads.
