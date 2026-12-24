using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>The one asset holding every tunable value. Code receives its plain data.</summary>
    [CreateAssetMenu(menuName = "Afterburn/Game Tuning")]
    public sealed class GameTuning : ScriptableObject
    {
        [SerializeField] private GameTuningData values = new GameTuningData();

        private GameTuningData inPlay;

        public GameTuningData Values => values;

        /// <summary>
        /// A copy for a running game. It follows every change made in the Inspector, except while a value
        /// would break the game, for instance a 0 on the way to 0.5. Then the last good values stay.
        /// TicksPerSecond only changes with the next start, because the clock of a game cannot.
        /// </summary>
        public GameTuningData BeginPlay()
        {
            inPlay = new GameTuningData();
            Copy(values, inPlay);
            return inPlay;
        }

        /// <summary>The Unity editor calls this after every change. A build never does.</summary>
        private void OnValidate()
        {
            if (inPlay == null)
                return;
            var changed = new GameTuningData();
            Copy(values, changed);
            changed.TicksPerSecond = inPlay.TicksPerSecond;
            var problem = changed.FindProblem();
            if (problem == null)
            {
                Copy(changed, inPlay);
                inPlay.Changes++;
            }
            else
                Debug.LogWarning($"The game keeps the last good tuning. {problem}", this);
        }

        internal static void Copy(GameTuningData from, GameTuningData to) =>
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(from), to);
    }
}
