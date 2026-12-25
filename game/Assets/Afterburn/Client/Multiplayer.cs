using System;
using System.Linq;
using Afterburn.Net;
using Afterburn.Rules;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterburn.Client
{
    /// <summary>
    /// Keeps the session with other PCs from one arena to the next, and goes to the arena of each match. After the
    /// session, everyone flies alone again where they are.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class Multiplayer : MonoBehaviour
    {
        /// <summary>Starts the game as a host at once, for instance to try a match with two windows on one PC.</summary>
        private const string HostArgument = "-afterburn-host";

        /// <summary>The mode to host, by its name, such as 2v2. It comes after this. A duel without it.</summary>
        private const string ModeArgument = "-afterburn-mode";

        /// <summary>Joins at once. The address comes after it.</summary>
        private const string JoinArgument = "-afterburn-join";

        private static Multiplayer here;
        private bool commandLineRead;

        // Whether the scene that is open, or about to open, is the one of a match.
        private bool matchLoaded;

        public Session Session { get; } = new Session(() => new NetworkLink());

        /// <summary>Why the last session ended, until the player starts another one. Null when they ended it.</summary>
        public SessionEnd? Problem { get; private set; }

        /// <summary>The only one. It begins with the first flight.</summary>
        public static Multiplayer Here
        {
            get
            {
                if (here == null)
                {
                    here = new GameObject("Multiplayer").AddComponent<Multiplayer>();
                    // Edit mode, so a test, has no next scene.
                    if (Application.isPlaying)
                        DontDestroyOnLoad(here.gameObject);
                }
                return here;
            }
        }

        public void Host(string arena, GameTuningData tuning, GameMode mode = null)
        {
            Problem = null;
            Session.Host(arena, tuning, mode);
        }

        public void Join(string address, NetworkTuning network)
        {
            Problem = null;
            Session.Join(address, network);
        }

        /// <summary>Does what the command line of the game asks for, once.</summary>
        public void FollowCommandLine(string arena, GameTuningData tuning)
        {
            if (commandLineRead)
                return;
            commandLineRead = true;
            var arguments = Environment.GetCommandLineArgs();
            var join = Array.IndexOf(arguments, JoinArgument);
            var mode = Array.IndexOf(arguments, ModeArgument);
            if (Array.IndexOf(arguments, HostArgument) >= 0)
                Host(arena, tuning, mode >= 0 && mode + 1 < arguments.Length
                    ? GameMode.All.FirstOrDefault(each => each.Name == arguments[mode + 1]) : null);
            else if (join >= 0 && join + 1 < arguments.Length && MultiplayerPanel.IsAddress(arguments[join + 1]))
                Join(arguments[join + 1], tuning.Network);
        }

        /// <summary>The player wants to be alone again.</summary>
        public void Leave()
        {
            Session.Leave();
            if (matchLoaded)
                FlyAlone();
        }

        private void Awake()
        {
            Session.MatchBegins += GoToMatch;
            Session.Ended += why =>
            {
                Problem = why;
                if (matchLoaded)
                    FlyAlone();
            };
        }

        private void GoToMatch()
        {
            var arena = Session.Setup.Arena;
            var place = ArenaScenes.IndexOf(arena);
            // The name comes from another PC, which can have an arena that this version does not know.
            if (place < 0 || !ArenaScenes.All[place].Exists)
            {
                Session.End(SessionEnd.UnknownArena);
                return;
            }
            matchLoaded = true;
            SceneManager.LoadScene(arena);
        }

        private void FlyAlone()
        {
            matchLoaded = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        private void Update() => Session.Poll();

        private void OnDestroy() => Session.Dispose();
    }
}
