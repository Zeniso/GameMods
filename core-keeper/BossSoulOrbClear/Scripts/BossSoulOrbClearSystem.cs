using System.Collections.Generic;
using Unity.Entities;

namespace BossSoulOrbClear
{
    /// <summary>
    /// Clears a boss soul orb (SoulOrbCD) only when EVERY connected player has that orb's soul
    /// (SoulOrbCD.givesSoul) in their CollectedSoulsBuffer. Otherwise the orb keeps its normal lifetime.
    /// With zero connected players nothing is cleared.
    ///
    /// Why this is reliable (Core Keeper 1.3.1.2):
    /// - On join, StartGameRPCSystem fills the player entity's CollectedSoulsBuffer from the
    ///   character save (collectedSouls).
    /// - When a player collects a soul, PlayerController.CollectSoul sends Command.CollectSoul,
    ///   and PlayerCommand.ServerSystem calls EntityUtility.CollectSoul on that player entity,
    ///   which adds the soul to its CollectedSoulsBuffer.
    /// - Disconnected players' entities get Disabled (PlayerDisconnectSystem), so the default
    ///   query skips them.
    ///
    /// Removal uses the game's own path: enable EntityDestroyedCD on the orb, the same flag
    /// DestroyTimerSystem turns on when the orb's lifetime runs out; DestroyEntitiesSystem then
    /// destroys it. If an orb has no EntityDestroyedCD it is left alone.
    /// </summary>
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    public partial class BossSoulOrbClearSystem : PugSimulationSystemBase
    {
        private readonly List<Entity> _players = new List<Entity>();
        private readonly List<Entity> _orbsToClear = new List<Entity>();

        protected override void OnUpdate()
        {
            _players.Clear();
            int connectedPlayers = 0;
            foreach (var (ghost, player) in SystemAPI.Query<RefRO<PlayerGhost>>().WithEntityAccess())
            {
                connectedPlayers++;
                // A connected player without the buffer can't be checked: clear nothing (safe side).
                if (!EntityManager.HasComponent<CollectedSoulsBuffer>(player))
                {
                    base.OnUpdate();
                    return;
                }
                _players.Add(player);
            }

            if (connectedPlayers == 0)
            {
                base.OnUpdate();
                return;
            }

            _orbsToClear.Clear();
            foreach (var (orb, entity) in SystemAPI.Query<RefRO<SoulOrbCD>>().WithEntityAccess())
            {
                if (!EntityManager.HasComponent<EntityDestroyedCD>(entity)) continue;
                if (EntityManager.IsComponentEnabled<EntityDestroyedCD>(entity)) continue;
                if (EveryoneHasSoul(orb.ValueRO.givesSoul))
                {
                    _orbsToClear.Add(entity);
                }
            }

            foreach (Entity orb in _orbsToClear)
            {
                EntityManager.SetComponentEnabled<EntityDestroyedCD>(orb, true);
            }

            base.OnUpdate();
        }

        private bool EveryoneHasSoul(SoulID soul)
        {
            foreach (Entity player in _players)
            {
                DynamicBuffer<CollectedSoulsBuffer> souls = EntityManager.GetBuffer<CollectedSoulsBuffer>(player, true);
                bool found = false;
                for (int i = 0; i < souls.Length; i++)
                {
                    if (souls[i].soulId == soul)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) return false;
            }
            return true;
        }
    }
}
