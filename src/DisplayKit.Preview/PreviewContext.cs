using System;
using System.Collections.Generic;

namespace DisplayKit.Preview
{
    /// <summary>Marks a public static void Name(PreviewContext ctx) method as a scenario.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class DisplayKitScenarioAttribute : Attribute
    {
        public DisplayKitScenarioAttribute(string name = null) => Name = name;

        /// <summary>Scenario name used on the command line and as the output file name.</summary>
        public string Name { get; }

        public string Description { get; set; }
    }

    /// <summary>
    /// A preview player. Hub is a real ReferenceHub instance, but it only carries the fake
    /// connection identity needed by DisplayKit's hub overloads. Do not read game state from it.
    /// </summary>
    public sealed class PreviewPlayer
    {
        internal PreviewPlayer(int connectionId, string name, ReferenceHub hub)
        {
            ConnectionId = connectionId;
            Name = name;
            Hub = hub;
        }

        public int ConnectionId { get; }

        public string Name { get; }

        public ReferenceHub Hub { get; }

        public static implicit operator ReferenceHub(PreviewPlayer player) => player.Hub;

        public static implicit operator int(PreviewPlayer player) => player.ConnectionId;
    }

    /// <summary>Drives one scenario: players joining/leaving and recording frames.</summary>
    public sealed class PreviewContext
    {
        private readonly List<PreviewPlayer> _players = new List<PreviewPlayer>();

        internal PreviewContext(SceneRecorder recorder) => Recorder = recorder;

        internal SceneRecorder Recorder { get; }

        public IReadOnlyList<PreviewPlayer> Players => _players;

        /// <summary>Simulated seconds since the scenario started, used for labels and timing.</summary>
        public float Time { get; set; }

        /// <summary>
        /// Adds a player and gives it a sequential preview connection ID. A globally spawned
        /// canvas receives this player like a late joiner.
        /// </summary>
        public PreviewPlayer AddPlayer(string name = null)
        {
            PreviewPlayer player = PreviewWorld.AddPlayer(name);
            _players.Add(player);
            return player;
        }

        /// <summary>Adds a player with an explicit connection ID.</summary>
        public PreviewPlayer AddPlayer(int connectionId, string name = null)
        {
            PreviewPlayer player = PreviewWorld.AddPlayer(name, connectionId);
            _players.Add(player);
            return player;
        }

        /// <summary>
        /// Removes the player from all canvases' observer sets. It does not destroy canvases;
        /// destroy per-player canvases explicitly when the player leaves.
        /// </summary>
        public void RemovePlayer(PreviewPlayer player)
        {
            if (player == null) return;
            PreviewWorld.RemovePlayer(player);
            _players.Remove(player);
        }

        /// <summary>
        /// Simulates clients acknowledging pending canvas construction (and delivers any
        /// OnPlayerCanvasConstructed side effects) without recording a frame. Use this if your
        /// scenario wants to call Show() after Spawn() where the real server would need the
        /// client acknowledgement first.
        /// </summary>
        public void Settle() => PreviewWorld.PrepareFrame();

        /// <summary>Records the current state of every live canvas.</summary>
        public void Frame(string label = null) => Recorder.Capture(label, Time);

        /// <summary>Advances Time and records a frame.</summary>
        public void Frame(float advanceSeconds, string label)
        {
            Time += advanceSeconds;
            Frame(label);
        }
    }
}
