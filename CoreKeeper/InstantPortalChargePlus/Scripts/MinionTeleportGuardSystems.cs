// Instant Portal Charge+ 1.7.0: keeps summoned minions alive while their owner teleports.
//
// Why this is needed (Core Keeper 1.3.1.2):
// - PlayerState.Teleporting.EnterState enables DisablePhysicsCD on the player for the whole teleport
//   (portal / map teleport and recall both use this state).
// - MinionHandlerSystem.TrackingJob (RunSimulationSystemGroup) marks every minion as destroyed when its owner has
//   DisablePhysicsCD enabled (same check it uses for a dead owner). So in vanilla, minions vanish the moment you teleport.
//
// Fix: right before MinionHandlerSystem runs, turn DisablePhysicsCD off for players that are in the Teleporting state,
// and turn it back on right after. Nothing else about the teleport changes. Dead or disconnected owners still lose
// their minions as in vanilla (TrackingJob checks health and Disabled separately).
using System.Collections.Generic;
using PlayerState;
using Unity.Entities;
using UnityEngine;

namespace InstantPortalCharge
{
    internal static class MinionTeleportGuard
    {
        // PlayerStateEnum value the game uses for Teleporting (TriggerUIActionsSystem: SetNextState((PlayerStateEnum)524288)).
        public const PlayerStateEnum TeleportingState = (PlayerStateEnum)524288;

        public static readonly List<Entity> Suppressed = new List<Entity>();
        public static readonly HashSet<Entity> Announced = new HashSet<Entity>();
    }

    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(RunSimulationSystemGroup))]
    [UpdateBefore(typeof(MinionHandlerSystem))]
    public partial class MinionTeleportGuardBeforeSystem : SystemBase
    {
        private readonly List<Entity> _teleporting = new List<Entity>();

        protected override void OnUpdate()
        {
            MinionTeleportGuard.Suppressed.Clear();
            _teleporting.Clear();

            foreach (var (playerState, player) in SystemAPI.Query<RefRO<PlayerStateCD>>()
                         .WithAll<PlayerGhost>()
                         .WithEntityAccess())
            {
                if (playerState.ValueRO.HasAnyState(MinionTeleportGuard.TeleportingState)) _teleporting.Add(player);
            }

            // Players who are no longer teleporting can be announced again next time.
            if (_teleporting.Count == 0) MinionTeleportGuard.Announced.Clear();

            foreach (Entity player in _teleporting)
            {
                if (!EntityManager.HasComponent<DisablePhysicsCD>(player)) continue;
                if (!EntityManager.IsComponentEnabled<DisablePhysicsCD>(player)) continue;

                EntityManager.SetComponentEnabled<DisablePhysicsCD>(player, false);
                MinionTeleportGuard.Suppressed.Add(player);

                if (MinionTeleportGuard.Announced.Add(player))
                    Debug.Log($"[{InstantPortalChargeMod.NAME}]: Player teleporting, keeping their minions.");
            }
        }
    }

    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    [UpdateInGroup(typeof(RunSimulationSystemGroup))]
    [UpdateAfter(typeof(MinionHandlerSystem))]
    public partial class MinionTeleportGuardAfterSystem : SystemBase
    {
        protected override void OnUpdate()
        {
            if (MinionTeleportGuard.Suppressed.Count == 0) return;
            // MinionHandlerSystem runs its jobs with Run(), but complete anything pending before touching the player.
            EntityManager.CompleteAllTrackedJobs();

            foreach (Entity player in MinionTeleportGuard.Suppressed)
            {
                if (!EntityManager.Exists(player) || !EntityManager.HasComponent<DisablePhysicsCD>(player)) continue;
                EntityManager.SetComponentEnabled<DisablePhysicsCD>(player, true);
            }
            MinionTeleportGuard.Suppressed.Clear();
        }
    }
}
