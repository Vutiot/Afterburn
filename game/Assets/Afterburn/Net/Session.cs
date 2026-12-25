using System;
using System.Collections.Generic;
using Afterburn.Rules;

namespace Afterburn.Net
{
    public enum SessionState
    {
        /// <summary>Alone.</summary>
        Off,

        /// <summary>Hosting, until enough players are here.</summary>
        Waiting,

        /// <summary>Asking a host, until it sends the match.</summary>
        Joining,
        Playing,
    }

    /// <summary>Why a session ended without the player asking for it.</summary>
    public enum SessionEnd
    {
        /// <summary>The other player left, or their PC does not answer any more.</summary>
        OtherLeft,
        HostNotFound,
        MatchIsFull,
        OtherVersion,

        /// <summary>For instance when another program uses the port.</summary>
        CannotHost,
        UnknownArena,
    }

    /// <summary>
    /// Playing with other PCs, from hosting or joining until somebody leaves. It can last for several matches, one
    /// for each arena. It tells when a match begins, and passes on the messages of that match.
    /// </summary>
    public sealed class Session : IDisposable
    {
        /// <summary>Raise it with every change to a message, so that two versions never play together.</summary>
        private const string Ticket = "Afterburn 3";

        private readonly Func<ILink> connect;

        // In the order of the player IDs, from player 1.
        private readonly List<ulong> guests = new List<ulong>();
        private ILink link;
        private string arena;
        private GameTuningData tuning;
        private GameMode mode;
        private int matches;

        /// <param name="connect">Makes a new link for every session.</param>
        public Session(Func<ILink> connect) => this.connect = connect;

        /// <summary>Time to go to the arena of Setup. The same session can begin another match later.</summary>
        public event Action MatchBegins;

        /// <summary>The session is over, and nobody on this PC asked for it.</summary>
        public event Action<SessionEnd> Ended;

        /// <summary>On the host: the player ID, and what they did.</summary>
        public event Action<int, InputMessage> InputArrived;

        /// <summary>On a PC that joined.</summary>
        public event Action<Snapshot> SnapshotArrived;

        public SessionState State { get; private set; }

        /// <summary>The match that is played now, or null.</summary>
        public MatchSetup Setup { get; private set; }

        public bool IsHost { get; private set; }

        /// <summary>The teams of the match that is hosted or played. Null when this PC only joined, or is alone.</summary>
        public GameMode Mode => mode;

        /// <param name="newArena">Where the match will be. ChangeArena changes it.</param>
        /// <param name="newMode">
        /// Who plays with whom. Without one, it is two teams and as many players as the Network tuning says.
        /// </param>
        public void Host(string newArena, GameTuningData newTuning, GameMode newMode = null)
        {
            Leave();
            (arena, tuning, IsHost) = (newArena, newTuning, true);
            mode = newMode ?? GameMode.OfPlayers(newTuning.Network.Players);
            Open();
            State = SessionState.Waiting;
            if (!link.Host(tuning.Network.Port, tuning.Network.GiveUpSeconds, Refuse))
                End(SessionEnd.CannotHost);
        }

        public void Join(string address, NetworkTuning network)
        {
            Leave();
            Open();
            State = SessionState.Joining;
            if (!link.Join(address, network.Port, network.GiveUpSeconds, Ticket))
                End(SessionEnd.HostNotFound);
        }

        /// <summary>For the host. During a match, everybody goes there and a new match begins.</summary>
        public void ChangeArena(string newArena)
        {
            arena = newArena;
            if (IsHost && State == SessionState.Playing)
                Begin();
        }

        public void SendInput(InputMessage message) => link?.SendToHost(MessageKind.Input, message.Write(), false);

        public void SendSnapshot(Snapshot snapshot)
        {
            var message = snapshot.Write();
            foreach (var guest in guests)
                link?.SendTo(guest, MessageKind.Snapshot, message, false);
        }

        /// <summary>Call once per frame, before the match runs.</summary>
        public void Poll() => link?.Poll();

        /// <summary>Ends the session because the player wants to. Does nothing without one.</summary>
        public void Leave()
        {
            link?.Dispose();
            link = null;
            guests.Clear();
            (State, Setup, IsHost, mode) = (SessionState.Off, null, false, null);
        }

        /// <summary>Ends the session for a reason that the player should know.</summary>
        public void End(SessionEnd why)
        {
            Leave();
            Ended?.Invoke(why);
        }

        public void Dispose() => Leave();

        private void Open()
        {
            // A link that was left can still have something to say.
            var opened = link = connect();
            opened.Joined += guest => { if (opened == link) Welcome(guest); };
            opened.Left += guest => { if (opened == link) Miss(guest); };
            opened.Closed += reason => { if (opened == link) End(WhyClosed(reason)); };
            opened.Received += (sender, kind, message) => { if (opened == link) Receive(sender, kind, message); };
        }

        private string Refuse(string ticket)
        {
            if (ticket != Ticket)
                return nameof(SessionEnd.OtherVersion);
            return State != SessionState.Waiting || guests.Count + 1 >= mode.Players
                ? nameof(SessionEnd.MatchIsFull) : null;
        }

        private void Welcome(ulong guest)
        {
            // Two PCs can be let in at the same moment, and the match began with the first one.
            if (State != SessionState.Waiting)
            {
                link.Remove(guest, nameof(SessionEnd.MatchIsFull));
                return;
            }
            guests.Add(guest);
            if (guests.Count + 1 == mode.Players)
                Begin();
        }

        private void Miss(ulong guest)
        {
            if (guests.Remove(guest) && State == SessionState.Playing)
                End(SessionEnd.OtherLeft);
        }

        private void Begin()
        {
            matches++;
            for (var player = 1; player <= guests.Count; player++)
                link.SendTo(guests[player - 1], MessageKind.Setup, Describe(player).Write(), true);
            Setup = Describe(0);
            State = SessionState.Playing;
            MatchBegins?.Invoke();
        }

        private MatchSetup Describe(int player) => new MatchSetup
        {
            Match = matches,
            Player = player,
            Teams = mode.TeamOfEach(),
            Arena = arena,
            Tuning = tuning,
        };

        private SessionEnd WhyClosed(string reason)
        {
            if (Enum.TryParse(reason, out SessionEnd known) && Enum.IsDefined(typeof(SessionEnd), known))
                return known;
            return State == SessionState.Joining ? SessionEnd.HostNotFound
                : State == SessionState.Waiting ? SessionEnd.CannotHost : SessionEnd.OtherLeft;
        }

        private void Receive(ulong sender, MessageKind kind, byte[] message)
        {
            if (IsHost)
            {
                var player = guests.IndexOf(sender) + 1;
                if (kind == MessageKind.Input && player > 0 && InputMessage.Read(message) is InputMessage input)
                    InputArrived?.Invoke(player, input);
            }
            else if (kind == MessageKind.Snapshot && Snapshot.Read(message) is Snapshot snapshot)
                SnapshotArrived?.Invoke(snapshot);
            else if (kind == MessageKind.Setup)
            {
                if (MatchSetup.Read(message) is not MatchSetup setup)
                {
                    // Without a match, both players would wait for each other forever.
                    End(SessionEnd.OtherVersion);
                    return;
                }
                Setup = setup;
                State = SessionState.Playing;
                MatchBegins?.Invoke();
            }
        }
    }
}
