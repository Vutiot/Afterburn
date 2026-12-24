using Afterburn.Client;
using NUnit.Framework;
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
        private string playersOwn;

        [OneTimeSetUp]
        public void Separate()
        {
            playersOwn = SavedSettings.Key;
            SavedSettings.Key = Key;
            PlayerPrefs.DeleteKey(Key);
        }

        [OneTimeTearDown]
        public void CleanUp()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            SavedSettings.Key = playersOwn;
        }
    }
}
