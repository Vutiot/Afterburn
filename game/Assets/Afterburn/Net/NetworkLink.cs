using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterburn.Net
{
    /// <summary>
    /// A link made with Netcode for GameObjects. It uses its connections and messages and nothing else: no network
    /// objects, no scenes, and no component that could move a Ship.
    /// </summary>
    public sealed class NetworkLink : ILink
    {
        private const int ConnectAttemptMilliseconds = 500;

        private readonly NetworkManager manager;
        private readonly UnityTransport transport;

        // What Netcode tells at any moment, until Poll.
        private readonly Queue<Action> events = new Queue<Action>();
        private string reason;
        private bool closed;

        public event Action<ulong> Joined;
        public event Action<ulong> Left;
        public event Action<string> Closed;
        public event Action<ulong, MessageKind, byte[]> Received;

        public NetworkLink()
        {
            // Not active yet, because Netcode looks at its configuration as soon as it is.
            var place = new GameObject("Network");
            place.SetActive(false);
            transport = place.AddComponent<UnityTransport>();
            manager = place.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ForceSamePrefabs = false,
            };
            manager.LogLevel = LogLevel.Error;
            place.SetActive(true);
            Object.DontDestroyOnLoad(place);
        }

        public bool Host(int port, float giveUpSeconds, Func<string, string> refuse)
        {
            manager.ConnectionApprovalCallback = (request, response) =>
            {
                response.CreatePlayerObject = false;
                var problem = request.ClientNetworkId == NetworkManager.ServerClientId
                    ? null : refuse(Encoding.UTF8.GetString(request.Payload ?? Array.Empty<byte>()));
                response.Approved = problem == null;
                response.Reason = problem;
            };
            manager.OnClientConnectedCallback += other =>
            {
                if (other != NetworkManager.ServerClientId)
                    events.Enqueue(() => Joined?.Invoke(other));
            };
            manager.OnClientDisconnectCallback += other =>
            {
                if (other != NetworkManager.ServerClientId)
                    events.Enqueue(() => Left?.Invoke(other));
            };
            manager.OnServerStopped += _ => Close();
            Configure("127.0.0.1", port, giveUpSeconds, "0.0.0.0");
            return manager.StartHost() && Listen();
        }

        public bool Join(string address, int port, float giveUpSeconds, string ticket)
        {
            manager.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(ticket);
            manager.OnClientDisconnectCallback += _ => reason = manager.DisconnectReason;
            manager.OnClientStopped += _ => Close();
            Configure(address, port, giveUpSeconds, null);
            return manager.StartClient() && Listen();
        }

        public void SendTo(ulong other, MessageKind kind, byte[] message, bool reliable)
        {
            // A PC can be gone before the game has heard of it.
            if (closed || !manager.IsListening || manager.IsServer && !manager.ConnectedClients.ContainsKey(other))
                return;
            using var writer = new FastBufferWriter(message.Length, Allocator.Temp);
            writer.WriteBytesSafe(message);
            manager.CustomMessagingManager.SendNamedMessage(
                NameOf(kind), other, writer,
                reliable ? NetworkDelivery.ReliableFragmentedSequenced : NetworkDelivery.Unreliable);
        }

        public void Remove(ulong other, string reason)
        {
            if (!closed && manager.IsListening && manager.ConnectedClients.ContainsKey(other))
                manager.DisconnectClient(other, reason);
        }

        public void SendToHost(MessageKind kind, byte[] message, bool reliable)
        {
            if (manager.IsConnectedClient)
                SendTo(NetworkManager.ServerClientId, kind, message, reliable);
        }

        public void Poll()
        {
            while (events.Count > 0)
                events.Dequeue()();
        }

        public void Dispose()
        {
            closed = true;
            events.Clear();
            if (manager == null)
                return;
            // This tells the other PC at once, instead of leaving it to wait. Netcode does it in its next update and
            // needs its transport until then.
            manager.Shutdown();
            if (!manager.ShutdownInProgress)
            {
                Object.Destroy(manager.gameObject);
                return;
            }
            manager.OnClientStopped += _ => Object.Destroy(manager.gameObject);
            manager.OnServerStopped += _ => Object.Destroy(manager.gameObject);
        }

        private void Configure(string address, int port, float giveUpSeconds, string listenAddress)
        {
            var milliseconds = Mathf.RoundToInt(giveUpSeconds * 1000f);
            transport.ConnectTimeoutMS = ConnectAttemptMilliseconds;
            transport.MaxConnectAttempts = Mathf.Max(1, milliseconds / ConnectAttemptMilliseconds);
            transport.DisconnectTimeoutMS = milliseconds;
            transport.SetConnectionData(address, (ushort)port, listenAddress);
        }

        private bool Listen()
        {
            foreach (MessageKind kind in Enum.GetValues(typeof(MessageKind)))
            {
                manager.CustomMessagingManager.RegisterNamedMessageHandler(NameOf(kind), (sender, reader) =>
                {
                    var message = new byte[reader.Length - reader.Position];
                    reader.ReadBytesSafe(ref message, message.Length);
                    events.Enqueue(() => Received?.Invoke(sender, kind, message));
                });
            }
            return true;
        }

        private void Close()
        {
            if (closed)
                return;
            closed = true;
            events.Enqueue(() => Closed?.Invoke(string.IsNullOrEmpty(reason) ? null : reason));
        }

        private static string NameOf(MessageKind kind) => "Afterburn." + kind;
    }
}
