using UnityEngine;

namespace Autech.LevelPlay
{
    /// <summary>
    /// Remembers the player's US "do not sell or share" choice between launches.
    /// </summary>
    internal static class CcpaOptOutStore
    {
        private const string OptOutKey = "Autech.LevelPlay.CcpaOptOut";

        public static bool IsOptedOut => PlayerPrefs.GetInt(OptOutKey, 0) == 1;

        public static void Save(bool optedOut)
        {
            int storedValue = 0;
            if (optedOut)
            {
                storedValue = 1;
            }

            PlayerPrefs.SetInt(OptOutKey, storedValue);
            PlayerPrefs.Save();
        }
    }
}
