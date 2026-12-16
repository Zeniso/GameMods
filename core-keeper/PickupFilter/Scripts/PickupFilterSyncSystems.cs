using System.Collections.Generic;
using System.Globalization;
using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace PickupFilter
{
    /// <summary>
    /// Client: sends this player's settings to the server when joining a world and whenever they change.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class PickupFilterClientSyncSystem : SystemBase
    {
        private const int ChunkChars = 500;
        private EntityQuery _inGameQuery;
        private bool _wasInGame;

        protected override void OnCreate()
        {
            PickupFilterMod.LoadConfig();
            _inGameQuery = GetEntityQuery(ComponentType.ReadOnly<NetworkStreamInGame>());
        }

        protected override void OnUpdate()
        {
            bool inGame = !_inGameQuery.IsEmpty;
            if (inGame && !_wasInGame) PickupFilterMod.LocalDirty = true; // (re)joined: resend
            _wasInGame = inGame;
            if (!inGame || !PickupFilterMod.LocalDirty) return;

            var ids = new List<int>(PickupFilterMod.LocalSkipItems);
            ids.Sort();

            var chunks = new List<string> { "" };
            foreach (int id in ids)
            {
                string s = id.ToString(CultureInfo.InvariantCulture);
                string cur = chunks[chunks.Count - 1];
                string next = cur.Length == 0 ? s : cur + "," + s;
                if (next.Length > ChunkChars) chunks.Add(s);
                else chunks[chunks.Count - 1] = next;
            }

            for (int c = 0; c < chunks.Count && c < 255; c++)
            {
                var rpc = new PickupFilterSyncRpc
                {
                    enabled = (byte)(PickupFilterMod.LocalEnabled ? 1 : 0),
                    ids = new FixedString512Bytes(chunks[c]),
                    chunk = (byte)c
                };
                Entity e = EntityManager.CreateEntity(typeof(PickupFilterSyncRpc), typeof(SendRpcCommandRequest));
                EntityManager.SetComponentData(e, rpc);
            }
            PickupFilterMod.LocalDirty = false;
        }
    }

    /// <summary>
    /// Server: stores each player's settings. The player is found from the sending connection
    /// (CommandTarget), never from data inside the RPC.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    public partial class PickupFilterServerSyncSystem : SystemBase
    {
        private EntityQuery _rpcQuery;

        protected override void OnCreate()
        {
            _rpcQuery = GetEntityQuery(ComponentType.ReadOnly<PickupFilterSyncRpc>(),
                                       ComponentType.ReadOnly<ReceiveRpcCommandRequest>());
        }

        protected override void OnUpdate()
        {
            // Forget players that are gone so a reused entity never inherits someone else's list.
            if (PickupFilterServerState.ByPlayer.Count > 0)
            {
                var gone = new List<Entity>();
                foreach (Entity p in PickupFilterServerState.ByPlayer.Keys)
                {
                    if (!EntityManager.Exists(p) || !EntityManager.HasComponent<PlayerGhost>(p) ||
                        EntityManager.HasComponent<Disabled>(p))
                        gone.Add(p);
                }
                foreach (Entity p in gone) PickupFilterServerState.ByPlayer.Remove(p);
            }

            if (_rpcQuery.IsEmpty) return;

            var entities = _rpcQuery.ToEntityArray(Allocator.Temp);
            // Group by sending connection, chunks in ascending order (query order is not guaranteed).
            var byConn = new Dictionary<Entity, List<Entity>>();
            for (int i = 0; i < entities.Length; i++)
            {
                Entity conn = EntityManager.GetComponentData<ReceiveRpcCommandRequest>(entities[i]).SourceConnection;
                if (!byConn.TryGetValue(conn, out List<Entity> l)) { l = new List<Entity>(); byConn[conn] = l; }
                l.Add(entities[i]);
            }
            var list = new List<Entity>();
            foreach (List<Entity> l in byConn.Values)
            {
                l.Sort((a, b) => EntityManager.GetComponentData<PickupFilterSyncRpc>(a).chunk
                    .CompareTo(EntityManager.GetComponentData<PickupFilterSyncRpc>(b).chunk));
                list.AddRange(l);
            }

            foreach (Entity rpcEntity in list)
            {
                PickupFilterSyncRpc rpc = EntityManager.GetComponentData<PickupFilterSyncRpc>(rpcEntity);
                Entity connection = EntityManager.GetComponentData<ReceiveRpcCommandRequest>(rpcEntity).SourceConnection;

                if (connection != Entity.Null && EntityManager.HasComponent<CommandTarget>(connection))
                {
                    Entity player = EntityManager.GetComponentData<CommandTarget>(connection).targetEntity;
                    if (player != Entity.Null && EntityManager.HasComponent<PlayerGhost>(player))
                    {
                        PickupFilterServerState.Entry entry = PickupFilterServerState.GetOrCreate(player);
                        entry.Enabled = rpc.enabled != 0;
                        if (rpc.chunk == 0) entry.Items.Clear();
                        PickupFilterMod.Parse(rpc.ids.ToString(), entry.Items, keepExisting: true);
                    }
                }
                EntityManager.DestroyEntity(rpcEntity);
            }
            entities.Dispose();
        }
    }
}
