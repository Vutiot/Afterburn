using System;
using System.Text;
using Afterburn.Rules;

namespace Afterburn.Client
{
    /// <summary>What the settings panel says, in French, for Al.</summary>
    public static class SettingsLook
    {
        /// <summary>The key is the same letter on an AZERTY keyboard.</summary>
        public const string Button = "Réglages (O)";
        public const string Reset = "Valeurs d'origine";
        public const string Copy = "Copier mes réglages";
        public const string Copied = "Copié !";
        public const string Unused = "non utilisé";

        public static string Title(FlightModel model) => $"RÉGLAGES : {FlightModelLook.TabName(model).ToUpperInvariant()}";

        public static string Name(FlightSetting setting) => setting switch
        {
            FlightSetting.DashSpeed => "Force du dash",
            FlightSetting.CruiseSpeed => "Vitesse de croisière",
            FlightSetting.Acceleration => "Accélération",
            FlightSetting.DriftSensitivity => "Sensibilité du drift",
            FlightSetting.TurnSensitivity => "Sensibilité des virages",
            FlightSetting.Gravity => "Gravité en chute",
            FlightSetting.DashKept => "Vitesse gardée après le dash",
            _ => throw new ArgumentOutOfRangeException(nameof(setting)),
        };

        /// <summary>What it does, in a few words.</summary>
        public static string Explanation(FlightModel model, FlightSetting setting) => setting switch
        {
            FlightSetting.DashSpeed => "Vitesse ajoutée d'un coup",
            FlightSetting.CruiseSpeed => "Vitesse maximale sans dash",
            FlightSetting.Acceleration => "Atteint plus vite la croisière",
            FlightSetting.DriftSensitivity => FlightSliders.Of(model, setting) == null
                ? "Pas de drift dans ce mode"
                : "Glisse plus longue, nez plus vif",
            FlightSetting.TurnSensitivity => "Vitesse à laquelle le nez tourne",
            FlightSetting.Gravity => model == FlightModel.Rocket ? "Moteurs coupés ou sans poussée" : "Moteurs coupés",
            FlightSetting.DashKept => "Tant qu'on continue de pousser",
            _ => throw new ArgumentOutOfRangeException(nameof(setting)),
        };

        /// <summary>Instead of the explanation, for a value that the game cannot use.</summary>
        public static string LeftOut(FlightSetting setting, float original) =>
            $"Impossible, reste à {Describe(setting, original)}";

        public static string Describe(FlightSetting setting, float value) => $"{value:0.#} {Unit(setting)}";

        /// <summary>Every value of every flight model on offer, to send to somebody.</summary>
        public static string Describe(FlightSettings settings, GameTuningData originals)
        {
            var text = new StringBuilder("Afterburn, mes réglages (* = changé, origine entre parenthèses)");
            foreach (var model in FlightModels.Offered)
            {
                text.Append("\n\n").Append(FlightModelLook.Title(model));
                foreach (var setting in FlightSliders.All)
                {
                    var slider = FlightSliders.Of(model, setting);
                    if (slider == null)
                        continue;
                    var original = Describe(setting, slider.Original(originals));
                    text.Append(settings.Of(model, setting) is float value
                        ? $"\n* {Name(setting)} : {Describe(setting, value)} ({original})"
                        : $"\n  {Name(setting)} : {original}");
                }
            }
            return text.ToString();
        }

        private static string Unit(FlightSetting setting) => setting switch
        {
            FlightSetting.DashSpeed or FlightSetting.CruiseSpeed => "m/s",
            FlightSetting.Acceleration or FlightSetting.Gravity => "m/s²",
            _ => "%",
        };
    }
}
