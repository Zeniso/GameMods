// Instant Portal Charge+ 1.7.0: summoned minions follow their owner when the owner teleports.
// Always on (no setting).
// Uses MinionCD + OwnerReferenceCD.owner and LocalTransform.
// A teleport is detected as a large position jump of the player between two updates.
// (Vanilla MinionHandlerSystem.TeleportJob only un-sticks a minion from a wall by writing LocalTransform; it is not
// a follow-on-teleport feature, so writing LocalTransform the same way is what the game itself does.)
// Minions only survive until this point because MinionTeleportGuardSystems.cs keeps them alive during the teleport.
using System.Collections.Generic;
using UnityEngine;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace InstantPortalCharge
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    public partial class MinionTeleportSystem : PugSimulationSystemBase
    {
        // A player moving more than this many tiles between two updates counts as a teleport.
        // Normal walking, boats and minecarts move far less than this per update.
        private const float TeleportDistance = 12f;
        private const float TeleportDistanceSq = TeleportDistance * TeleportDistance;

        // Minions further than this from the owner's new position are moved.
        private const float MinionCatchUpDistanceSq = 8f * 8f;

        private readonly Dictionary<Entity, float3> _lastPlayerPos = new Dictionary<Entity, float3>();
        private readonly HashSet<Entity> _seenPlayers = new HashSet<Entity>();
        private readonly List<Entity> _stale = new List<Entity>();

        // Small offsets around the player so several minions don't land on the same spot.
        private static readonly float3[] Offsets =
        {
            new float3(1f, 0f, 0f), new float3(-1f, 0f, 0f), new float3(0f, 0f, 1f), new float3(0f, 0f, -1f),
            new float3(1f, 0f, 1f), new float3(-1f, 0f, 1f), new float3(1f, 0f, -1f), new float3(-1f, 0f, -1f),
        };

        protected override void OnUpdate()
        {
            _seenPlayers.Clear();

            foreach (var (playerTransform, player) in SystemAPI.Query<RefRO<LocalTransform>>()
                         .WithAll<PlayerGhost>()
                         .WithEntityAccess())
            {
                float3 now = playerTransform.ValueRO.Position;
                _seenPlayers.Add(player);

                if (_lastPlayerPos.TryGetValue(player, out float3 before) &&
                    math.distancesq(before, now) > TeleportDistanceSq)
                {
                    MoveMinions(player, now);
                }

                _lastPlayerPos[player] = now;
            }

            // Forget players who left.
            _stale.Clear();
            foreach (var kv in _lastPlayerPos)
            {
                if (!_seenPlayers.Contains(kv.Key)) _stale.Add(kv.Key);
            }
            foreach (var e in _stale) _lastPlayerPos.Remove(e);

            base.OnUpdate();
        }

        private void MoveMinions(Entity player, float3 destination)
        {
            int slot = 0;
            foreach (var (minionTransform, owner) in SystemAPI.Query<RefRW<LocalTransform>, RefRO<OwnerReferenceCD>>()
                         .WithAll<MinionCD>()
                         .WithNone<EntityDestroyedCD>())
            {
                if (owner.ValueRO.owner != player) continue;
                if (math.distancesq(minionTransform.ValueRO.Position, destination) <= MinionCatchUpDistanceSq) continue;

                minionTransform.ValueRW.Position = destination + Offsets[slot % Offsets.Length];
                slot++;
            }

            if (slot > 0)
                Debug.Log($"[{InstantPortalChargeMod.NAME}]: Moved {slot} minion(s) to their owner after teleport.");
        }
    }
}
