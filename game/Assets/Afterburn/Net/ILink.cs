using System;

namespace Afterburn.Net
{
    /// <summary>What a message is about. It tells the receiver how to read it.</summary>
    public enum MessageKind : byte
    {
        Setup,
        Input,
        Snapshot,
    }

    /// <summary>
    /// A connection between PCs that carries messages, and knows nothing about the game. Nothing happens outside
    /// Poll, so a message never arrives in the middle of a tick.
    /// </summary>
    public interface ILink : IDisposable
    {
        /// <summary>On the host: another PC is connected. It gives the ID of that PC.</summary>
        event Action<ulong> Joined;

        /// <summary>On the host: that PC is gone.</summary>
        event Action<ulong> Left;

        /// <summary>The connection is over, or was never there. It gives the reason of the host, or null.</summary>
        event Action<string> Closed;

        /// <summary>From whom, about what, and the message itself.</summary>
        event Action<ulong, MessageKind, byte[]> Received;

        /// <param name="refuse">
        /// Tells for the ticket of a PC that wants to join why it may not, or returns null. It may be called at any
        /// moment.
        /// </param>
        /// <returns>Whether other PCs can join now.</returns>
        bool Host(int port, float giveUpSeconds, Func<string, string> refuse);

        /// <returns>Whether it tries now. Closed tells when that fails.</returns>
        bool Join(string address, int port, float giveUpSeconds, string ticket);

        /// <summary>To one PC that joined, from the host.</summary>
        void SendTo(ulong other, MessageKind kind, byte[] message, bool reliable);

        /// <summary>On the host: ends the connection to one PC. Its Closed gives this reason.</summary>
        void Remove(ulong other, string reason);

        void SendToHost(MessageKind kind, byte[] message, bool reliable);

        /// <summary>Call once per frame.</summary>
        void Poll();
    }
}
