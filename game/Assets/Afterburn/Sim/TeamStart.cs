using UnityEngine;

namespace Afterburn.Sim
{
    /// <summary>Marks where a team starts in an arena. The simulation never uses names or coordinates.</summary>
    public sealed class TeamStart : MonoBehaviour
    {
        [SerializeField] private int teamId;

        public int TeamId => teamId;
    }
}
