using System;
using System.Globalization;
using System.Linq;
using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Client
{
    /// <summary>
    /// Keeps what the player adjusted from one session to the next, on this PC and outside the GameTuning asset.
    /// Whatever cannot be read, or no longer fits its slider, is the original again.
    /// </summary>
    public static class SavedSettings
    {
        /// <summary>Change it when an old value would mean something else.</summary>
        private const string Version = "1";
        private const char Separator = ';';

        public const string PlayersKey = "Afterburn.FlightSettings";

        /// <summary>
        /// The place in PlayerPrefs. Tests use another one, because all the copies of the game on a PC share them.
        /// </summary>
        public static string Key { get; set; } = PlayersKey;

        private static string HidesMenuKey => Key + ".HidesMenu";

        /// <summary>Whether the player took the menu off the screen.</summary>
        public static bool HidesMenu
        {
            get => PlayerPrefs.GetInt(HidesMenuKey, 0) == 1;
            set
            {
                if (value)
                    PlayerPrefs.SetInt(HidesMenuKey, 1);
                else
                    PlayerPrefs.DeleteKey(HidesMenuKey);
                PlayerPrefs.Save();
            }
        }

        public static FlightSettings Load() => Read(PlayerPrefs.GetString(Key, ""));

        public static void Save(FlightSettings settings)
        {
            if (settings.Equals(FlightSettings.None))
                PlayerPrefs.DeleteKey(Key);
            else
                PlayerPrefs.SetString(Key, Write(settings));
            PlayerPrefs.Save();
        }

        /// <summary>For instance "1;Hover.CruiseSpeed=95;GripDrift.DashSpeed=150".</summary>
        public static string Write(FlightSettings settings)
        {
            var values =
                from model in FlightModels.Offered
                from setting in FlightSliders.All
                let value = settings.Of(model, setting)
                where value != null
                select Name(model, setting) + value.Value.ToString(CultureInfo.InvariantCulture);
            return string.Join(Separator, values.Prepend(Version));
        }

        public static FlightSettings Read(string saved)
        {
            var settings = FlightSettings.None;
            var parts = saved.Split(Separator);
            if (parts[0] != Version)
                return settings;
            foreach (var model in FlightModels.Offered)
            {
                foreach (var setting in FlightSliders.All)
                {
                    var name = Name(model, setting);
                    var part = parts.FirstOrDefault(candidate => candidate.StartsWith(name, StringComparison.Ordinal));
                    if (part != null
                        && float.TryParse(
                            part.Substring(name.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                        && FlightSliders.Of(model, setting)?.Allows(value) == true)
                    {
                        settings = settings.With(model, setting, value);
                    }
                }
            }
            return settings;
        }

        /// <summary>
        /// Rocket flies by new rules since its first version, so what was adjusted for that one is left behind. The
        /// others keep theirs.
        /// </summary>
        private static string Name(FlightModel model, FlightSetting setting) =>
            $"{(model == FlightModel.Rocket ? "Rocket2" : model.ToString())}.{setting}=";
    }
}
