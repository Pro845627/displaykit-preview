using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
#if NETFRAMEWORK
using System.Runtime.Serialization;
#endif
using DisplayKit.Enums;
using DisplayKit.Elements;
using DisplayKit.Messages;
using Mirror;

namespace DisplayKit.Preview
{
    /// <summary>
    /// A stand-in client connection. It exists so DisplayKit's real Spawn/Show/Hide/Destroy
    /// paths can run unchanged; Send intercepts the resulting Mirror payloads instead of
    /// touching a real transport. It is intentionally never constructed: Mirror's connection
    /// constructor calls into the Unity runtime, so instances are created as uninitialized
    /// objects and only the fields DisplayKit needs are set.
    /// </summary>
    internal sealed class PreviewConnection : NetworkConnectionToClient
    {
        public int PreviewId;

        // This constructor exists only to satisfy C#; instances are created uninitialized.
        public PreviewConnection(int id) : base(id) { }

        public override void Send(ArraySegment<byte> segment, int channelId)
        {
            PreviewWorld.OnConnectionMessage(PreviewId, segment);
        }

        protected override void SendToTransport(ArraySegment<byte> segment, int channelId)
        {
            // DisplayKit sends ArraySegment<byte> through Send(ArraySegment, int), which is
            // overridden above. This override is only here in case a mirror path reaches it.
        }
    }

    /// <summary>
    /// The preview's fake server world. It owns the preview players, the fake Mirror connections
    /// registered in NetworkServer.connections, and the per-viewer canvas visibility map.
    /// All DisplayKit state itself is the real 15.0 server-side state.
    /// </summary>
    internal static class PreviewWorld
    {
        private sealed class VisibilityChange
        {
            public int CanvasId;
            public int PlayerId;
            public bool Visible;
        }

        private static readonly FieldInfo ConnectionIdField =
            typeof(NetworkConnection).GetField("connectionId", BindingFlags.Public | BindingFlags.Instance);

        private static readonly FieldInfo IdentityConnectionField =
            typeof(NetworkIdentity).GetField("_connectionToClient", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo BehaviourIdentityCacheField =
            typeof(NetworkBehaviour).GetField("_identityCache", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly FieldInfo BehaviourIdentitySetField =
            typeof(NetworkBehaviour).GetField("_identitySet", BindingFlags.NonPublic | BindingFlags.Instance);

        private static readonly MethodInfo AcknowledgeConstructedMethod =
            typeof(DisplayCanvas).GetMethod("InternalPlayerCanvasConstructed",
                BindingFlags.Instance | BindingFlags.NonPublic);

        // DisplayKit's client-to-server acknowledgement is what makes a server-side observer
        // Constructed. The preview cannot run the client, so it invokes the same private handler.
        private static readonly ushort CanvasVisibilityMessageId =
            NetworkMessageId<CanvasVisibilityMessage>.Id;

        private static readonly List<PreviewPlayer> PlayerList = new List<PreviewPlayer>();
        private static readonly Dictionary<int, PreviewConnection> Connections =
            new Dictionary<int, PreviewConnection>();

        // Key: (canvas id << 32) | player id. Value: whether this viewer currently sees the canvas.
        private static readonly Dictionary<long, bool> Visibility = new Dictionary<long, bool>();
        private static readonly List<VisibilityChange> PendingVisibility = new List<VisibilityChange>();

        private static int _nextConnectionId = 1;

        public static IReadOnlyList<PreviewPlayer> Players => PlayerList;

        public static PreviewPlayer AddPlayer(string name, int? connectionId = null)
        {
            int id = connectionId ?? _nextConnectionId++;
            if (id <= 0)
                throw new ArgumentOutOfRangeException(nameof(connectionId), "Connection IDs must be positive.");
            if (connectionId.HasValue && id >= _nextConnectionId)
                _nextConnectionId = id + 1;
            if (Connections.ContainsKey(id) || NetworkServer.connections.ContainsKey(id))
                throw new InvalidOperationException("A preview player already uses connection ID " + id);

            PreviewConnection connection = CreateConnection(id);
            ReferenceHub hub = CreateIdentityOnlyHub(connection);

            PreviewPlayer player = new PreviewPlayer(id, name ?? $"Player{id}", hub);
            Connections.Add(id, connection);
            NetworkServer.connections[id] = connection;
            PlayerList.Add(player);

            // Mirror the server-side ReferenceHub.OnPlayerAdded handler DisplayKit registers for
            // globally spawned canvases. The fake hub is only used as an identity here.
            foreach (DisplayCanvas canvas in DisplayKitManager.ServerCanvases.Values.ToList())
            {
                if (canvas.IsGloballySpawned && !canvas.Observers.ContainsKey(id))
                    canvas.Spawn(id);
            }

            return player;
        }

        public static void RemovePlayer(PreviewPlayer player)
        {
            if (player == null) return;
            int id = player.ConnectionId;

            foreach (DisplayCanvas canvas in DisplayKitManager.ServerCanvases.Values.ToList())
                canvas.Observers.Remove(id);

            NetworkServer.connections.Remove(id);
            Connections.Remove(id);
            PlayerList.Remove(player);

            foreach (long key in Visibility.Keys.Where(k => (int)(k & 0xFFFFFFFFL) == id).ToList())
                Visibility.Remove(key);
        }

        public static void Reset()
        {
            foreach (DisplayCanvas canvas in DisplayKitManager.ServerCanvases.Values.ToList())
            {
                try { canvas.Destroy(); }
                catch { /* scenario may have already torn it down */ }
            }

            DisplayKitManager.ServerCanvases.Clear();
            NetworkServer.connections.Clear();

            Connections.Clear();
            PlayerList.Clear();
            Visibility.Clear();
            PendingVisibility.Clear();
            _nextConnectionId = 1;

            // Starting each scenario from a clean ID sequence keeps scene files stable.
            DisplayKitManager.IdGenerator.Reset();
        }

        /// <summary>
        /// Simulates the server receiving Constructed acknowledgements and then applies any
        /// visibility messages emitted by the real Show/Hide calls. Called before a frame is
        /// recorded and before deciding whether an implicit final frame is needed.
        /// </summary>
        public static void PrepareFrame()
        {
            for (int round = 0; round < 16; round++)
            {
                bool acked = AcknowledgeConstructingObservers();
                bool visibilityApplied = ApplyVisibilityMessages();
                if (!acked && !visibilityApplied)
                    break;
            }

            EnsureVisibilityForAllObservers();
            CleanupVisibility();
        }

        private static bool AcknowledgeConstructingObservers()
        {
            bool any = false;

            foreach (DisplayCanvas canvas in DisplayKitManager.ServerCanvases.Values.ToList())
            {
                // Snapshot because the acknowledgement event is user code and may mutate observers.
                foreach (KeyValuePair<int, ObserverStatus> observer in canvas.Observers.ToList())
                {
                    if (observer.Value != ObserverStatus.Constructing)
                        continue;

                    // The client builds with the canvas's initial visibility when it receives
                    // the Construct message. This is the closest point the preview can observe;
                    // typical plugin code does not mutate DefaultVisibility between Spawn and ack.
                    EnsureVisibility(canvas.Id.Value, observer.Key,
                        canvas.DefaultVisibility == CanvasVisibility.Visible);

                    any = true;
                    try
                    {
                        AcknowledgeConstructedMethod.Invoke(canvas, new object[] { observer.Key, canvas.Id.Value });
                    }
                    catch (TargetInvocationException ex)
                    {
                        throw new InvalidOperationException(
                            "DisplayKit's OnPlayerCanvasConstructed handler failed.", ex.InnerException ?? ex);
                    }
                }
            }

            return any;
        }

        private static bool ApplyVisibilityMessages()
        {
            if (PendingVisibility.Count == 0)
                return false;

            foreach (VisibilityChange change in PendingVisibility)
            {
                DisplayCanvas canvas;
                if (!DisplayKitManager.ServerCanvases.TryGetValue(change.CanvasId, out canvas))
                    continue;
                if (!canvas.Observers.ContainsKey(change.PlayerId))
                    continue;

                Visibility[Key(change.CanvasId, change.PlayerId)] = change.Visible;
            }

            PendingVisibility.Clear();
            return true;
        }

        private static void EnsureVisibilityForAllObservers()
        {
            foreach (DisplayCanvas canvas in DisplayKitManager.ServerCanvases.Values)
            {
                foreach (KeyValuePair<int, ObserverStatus> observer in canvas.Observers)
                {
                    if (observer.Value == ObserverStatus.Constructed)
                    {
                        EnsureVisibility(canvas.Id.Value, observer.Key,
                            canvas.DefaultVisibility == CanvasVisibility.Visible);
                    }
                }
            }
        }

        private static void CleanupVisibility()
        {
            foreach (long key in Visibility.Keys.ToList())
            {
                int canvasId = (int)(key >> 32);
                int playerId = (int)(key & 0xFFFFFFFFL);

                DisplayCanvas canvas;
                if (!DisplayKitManager.ServerCanvases.TryGetValue(canvasId, out canvas) ||
                    !canvas.Observers.ContainsKey(playerId))
                {
                    Visibility.Remove(key);
                }
            }
        }

        private static void EnsureVisibility(int canvasId, int playerId, bool visible)
        {
            long key = Key(canvasId, playerId);
            if (!Visibility.ContainsKey(key))
                Visibility[key] = visible;
        }

        internal static bool GetVisibility(DisplayCanvas canvas, int playerId)
        {
            bool visible;
            if (Visibility.TryGetValue(Key(canvas.Id.Value, playerId), out visible))
                return visible;
            return canvas.DefaultVisibility == CanvasVisibility.Visible;
        }

        private static long Key(int canvasId, int playerId)
        {
            return ((long)canvasId << 32) | (uint)playerId;
        }

        private static PreviewConnection CreateConnection(int id)
        {
            PreviewConnection connection =
                (PreviewConnection)CreateUninitializedObject(typeof(PreviewConnection));
            connection.PreviewId = id;
            ConnectionIdField.SetValue(connection, id);
            return connection;
        }

        /// <summary>
        /// Creates a ReferenceHub that is sufficient for DisplayKit's hub-based overloads
        /// (Spawn/Show/Hide only read hub.connectionToClient.connectionId). It is not a usable
        /// in-game player object; game-state reads from it should be avoided.
        /// </summary>
        private static ReferenceHub CreateIdentityOnlyHub(PreviewConnection connection)
        {
            NetworkIdentity identity =
                (NetworkIdentity)CreateUninitializedObject(typeof(NetworkIdentity));
            IdentityConnectionField.SetValue(identity, connection);

            ReferenceHub hub = (ReferenceHub)CreateUninitializedObject(typeof(ReferenceHub));
            BehaviourIdentityCacheField.SetValue(hub, identity);
            BehaviourIdentitySetField.SetValue(hub, true);
            return hub;
        }

        private static object CreateUninitializedObject(Type type)
        {
#if NETFRAMEWORK
            return FormatterServices.GetUninitializedObject(type);
#else
            return RuntimeHelpers.GetUninitializedObject(type);
#endif
        }

        internal static void OnConnectionMessage(int connectionId, ArraySegment<byte> segment)
        {
            if (segment.Count < 7 || segment.Array == null)
                return;

            ushort messageId = BitConverter.ToUInt16(segment.Array, segment.Offset);
            if (messageId != CanvasVisibilityMessageId)
                return;

            int canvasId = BitConverter.ToInt32(segment.Array, segment.Offset + 2);
            bool visible = segment.Array[segment.Offset + 6] != 0;

            PendingVisibility.Add(new VisibilityChange
            {
                CanvasId = canvasId,
                PlayerId = connectionId,
                Visible = visible
            });
        }
    }
}
