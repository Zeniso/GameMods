using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace PickupFilter
{
    /// <summary>Client -> server: this connection's player sends their own filter settings.</summary>
    public struct PickupFilterSyncRpc : IRpcCommand
    {
        public byte enabled;
        /// <summary>Comma separated ObjectIDs. Split across several RPCs if longer than 500 chars.</summary>
        public FixedString512Bytes ids;
        /// <summary>Chunk index, 0 = first chunk (replaces the stored list).</summary>
        public byte chunk;
    }

    /// <summary>Server-side copy of each player's filter, keyed by the server player entity.</summary>
    public static class PickupFilterServerState
    {
        public class Entry
        {
            public bool Enabled = true;
            public readonly HashSet<int> Items = new HashSet<int>();
        }

        public static readonly Dictionary<Entity, Entry> ByPlayer = new Dictionary<Entity, Entry>();

        public static Entry GetOrCreate(Entity player)
        {
            if (!ByPlayer.TryGetValue(player, out Entry e))
            {
                e = new Entry();
                ByPlayer[player] = e;
            }
            return e;
        }

        /// <summary>True if this player currently filters the given ObjectID.</summary>
        public static bool Filters(Entity player, int objectId)
        {
            return ByPlayer.TryGetValue(player, out Entry e) && e.Enabled && e.Items.Contains(objectId);
        }
    }
}
