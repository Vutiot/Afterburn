using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace Afterburn.Client
{
    /// <summary>
    /// The places to fly in, in the order the player sees them. Each has its own scene, and can be chosen as
    /// soon as that scene is in the build settings.
    /// </summary>
    public static class ArenaScenes
    {
        private const string Folder = "Assets/Afterburn/Client/";

        public readonly struct Arena
        {
            public readonly string Name;
            public readonly string Scene;

            public Arena(string name, string scene)
            {
                Name = name;
                Scene = scene;
            }

            public bool Exists => SceneUtility.GetBuildIndexByScenePath(Scene) >= 0;

            /// <summary>What the player reads.</summary>
            public string Label => Exists ? Name : Name + " (bientôt)";
        }

        public static readonly IReadOnlyList<Arena> All = new[]
        {
            new Arena("Salle de test", Folder + "TestRoom.unity"),
            new Arena("Mine", Folder + "Mine.unity"),
            new Arena("Épaves", Folder + "Wrecks.unity"),
        };

        /// <summary>-1 for a scene that is not an arena.</summary>
        public static int IndexOf(string scene)
        {
            for (var i = 0; i < All.Count; i++)
            {
                if (All[i].Scene == scene)
                    return i;
            }
            return -1;
        }

        /// <summary>The next one that exists, and the first one after the last.</summary>
        public static int After(int arena)
        {
            for (var step = 1; step <= All.Count; step++)
            {
                var next = (arena + step) % All.Count;
                if (All[next].Exists)
                    return next;
            }
            return arena;
        }
    }
}
