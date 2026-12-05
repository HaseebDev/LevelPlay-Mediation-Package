namespace Autech.LevelPlay
{
    /// <summary>
    /// Which consent flow runs before LevelPlay initializes. Chosen on
    /// VerifyLevelPlay with the Use InMobi Consent and Use Local Consent
    /// toggles, of which only one can be on.
    /// </summary>
    public enum ConsentProvider
    {
        /// <summary>The InMobi CMP (IAB TCF v2.2, Google-certified). The default.</summary>
        InMobiCmp = 0,

        /// <summary>The package's own consent form. Not an IAB TCF CMP.</summary>
        LocalForm = 1,

        /// <summary>
        /// The package collects no consent: no form is shown and no GDPR decision
        /// is passed to the ad networks. Only for apps that collect consent
        /// themselves or never serve GDPR regions.
        /// </summary>
        None = 2
    }
}
