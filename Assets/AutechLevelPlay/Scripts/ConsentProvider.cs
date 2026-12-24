namespace Autech.LevelPlay
{
    /// <summary>
    /// Which consent flow runs before LevelPlay initializes. Chosen on
    /// VerifyLevelPlay with the Use Local Consent toggle.
    /// </summary>
    public enum ConsentProvider
    {
        /// <summary>The package's own consent form, the default. Not an IAB TCF CMP.</summary>
        LocalForm = 0,

        /// <summary>
        /// The package collects no consent: no form is shown and no GDPR decision
        /// is passed to the ad networks. Only for apps that collect consent
        /// themselves or never serve GDPR regions.
        /// </summary>
        None = 1
    }
}
