using Afterburn.Rules;
using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>The one asset holding every tunable value. Code receives its plain data.</summary>
    [CreateAssetMenu(menuName = "Afterburn/Game Tuning")]
    public sealed class GameTuning : ScriptableObject
    {
        [SerializeField] private GameTuningData values = new GameTuningData();

        public GameTuningData Values => values;
    }
}
