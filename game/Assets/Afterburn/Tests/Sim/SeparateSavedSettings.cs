using Afterburn.Client;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Afterburn.Sim.Tests
{
    /// <summary>
    /// For every test in this namespace: no test reads or changes what the player saved on this PC, and none leaves
    /// anything behind.
    /// </summary>
    [SetUpFixture]
    public sealed class SeparateSavedSettings
    {
        public const string Key = "Afterburn.Tests.FlightSettings";

        [OneTimeSetUp]
        public void Separate()
        {
            SavedSettings.Key = Key;
            SavedSettings.HidesMenu = false;
            PlayerPrefs.DeleteKey(Key);
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            SavedSettings.HidesMenu = false;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            GiveBack();
        }

        /// <summary>
        /// A cancelled run never cleans up, and the editor keeps static values until Play. Any other key is there on
        /// purpose, for instance for a check in Play that must not touch what the player saved.
        /// </summary>
        [InitializeOnEnterPlayMode]
        internal static void GiveBack()
        {
            if (SavedSettings.Key == Key)
                SavedSettings.Key = SavedSettings.PlayersKey;
        }
    }
}
