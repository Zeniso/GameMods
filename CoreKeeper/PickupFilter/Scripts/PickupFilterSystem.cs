using Unity.Collections;
using Unity.Entities;
using Unity.NetCode;

namespace PickupFilter
{
    /// <summary>
    /// Stops a player's auto-pickup of items on that player's own list, so those items stay on the ground.
    ///
    /// How vanilla pickup works (Core Keeper 1.3.1.2):
    /// - PickUpItemSystem (PredictedSimulationSystemGroup) sets PickUpItemCD.state = 1 and targetEntity when an
    ///   item starts flying to a player. On arrival it queues MoveOrDropAllItems(item -> target)
    ///   (InventoryAction 10) in the InventoryChangeBuffer and sets state 5.
    /// - InventorySystemGroup (inside EndPredictedSimulationSystemGroup) then performs the move.
    /// This system runs between the two on both the server and the predicting client:
    /// - state 1 items heading to a player who filters them are cancelled right away (before the move starts),
    /// - any queued move of a filtered item into that player is removed,
    /// - cancelled items get state 3 with targetEntity = that player, the same state vanilla uses for an item a
    ///   player just dropped: it is not picked up again until that player walks away. Other players can still
    ///   pick it up.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation | WorldSystemFilterFlags.ClientSimulation)]
    [UpdateInGroup(typeof(PredictedSimulationSystemGroup))]
    [UpdateAfter(typeof(PickUpItemSystem))]
    [UpdateBefore(typeof(EndPredictedSimulationSystemGroup))]
    public partial class PickupFilterSystem : SystemBase
    {
        private const int ActionMoveOrDropAllItems = 10;
        private const int StateFlying = 1;
        private const int StateDroppedByPlayer = 3;
        private const int StatePickedUp = 5;

        private EntityQuery _changeBufferQuery;
        private bool _isServer;

        protected override void OnCreate()
        {
            PickupFilterMod.LoadConfig();
            _changeBufferQuery = GetEntityQuery(ComponentType.ReadOnly<InventoryChangeBuffer>());
            _isServer = World.IsServer();
        }

        protected override void OnUpdate()
        {
            // Items to put into the "dropped by this player" state: item -> player.
            var cancel = new NativeList<Entity>(Allocator.Temp);
            var cancelPlayer = new NativeList<Entity>(Allocator.Temp);

            // 1) Items that just started flying to a filtering player: stop them before they move.
            foreach (var (pickup, entity) in SystemAPI.Query<RefRO<PickUpItemCD>>().WithEntityAccess())
            {
                int st = (int)pickup.ValueRO.state;
                if (st != StateFlying && st != StatePickedUp) continue;
                Entity target = pickup.ValueRO.targetEntity;
                if (!PlayerFilters(entity, target)) continue;
                cancel.Add(entity);
                cancelPlayer.Add(target);
            }

            // 2) Queued moves of filtered items into players.
            if (!_changeBufferQuery.IsEmpty)
            {
                Entity bufferEntity = _changeBufferQuery.GetSingletonEntity();
                DynamicBuffer<InventoryChangeBuffer> changes = EntityManager.GetBuffer<InventoryChangeBuffer>(bufferEntity);
                for (int i = changes.Length - 1; i >= 0; i--)
                {
                    InventoryChangeData data = changes[i].inventoryChangeData;
                    if ((int)data.inventoryAction != ActionMoveOrDropAllItems) continue;

                    Entity source = data.inventory1;
                    Entity target = data.entityOrInventory2;
                    if (source == Entity.Null || !EntityManager.Exists(source)) continue;
                    if (!EntityManager.HasComponent<PickUpItemCD>(source)) continue; // only dropped items
                    if (!PlayerFilters(source, target)) continue;

                    changes.RemoveAt(i);
                    if (!Contains(cancel, source))
                    {
                        cancel.Add(source);
                        cancelPlayer.Add(target);
                    }
                }
            }

            for (int i = 0; i < cancel.Length; i++)
            {
                Entity item = cancel[i];
                if (!EntityManager.Exists(item) || !EntityManager.HasComponent<PickUpItemCD>(item)) continue;
                PickUpItemCD p = EntityManager.GetComponentData<PickUpItemCD>(item);
                p.state = (PickUpItemState)StateDroppedByPlayer;
                p.targetEntity = cancelPlayer[i];
                EntityManager.SetComponentData(item, p);
            }

            cancel.Dispose();
            cancelPlayer.Dispose();
        }

        private static bool Contains(NativeList<Entity> list, Entity e)
        {
            for (int i = 0; i < list.Length; i++) if (list[i] == e) return true;
            return false;
        }

        /// <summary>True if target is a player whose filter is on and lists the item's contents.</summary>
        private bool PlayerFilters(Entity item, Entity target)
        {
            if (target == Entity.Null || !EntityManager.Exists(target)) return false;
            if (!EntityManager.HasComponent<PlayerGhost>(target)) return false; // robot arms etc. stay vanilla
            if (!EntityManager.HasBuffer<ContainedObjectsBuffer>(item)) return false;
            DynamicBuffer<ContainedObjectsBuffer> contents = EntityManager.GetBuffer<ContainedObjectsBuffer>(item, true);
            if (contents.Length == 0) return false;
            int id = (int)contents[0].objectData.objectID;

            if (_isServer)
            {
                return PickupFilterServerState.Filters(target, id);
            }

            // Client prediction: only this client's own player, using the local settings.
            if (!EntityManager.HasComponent<GhostOwnerIsLocal>(target)) return false;
            return PickupFilterMod.LocalEnabled && PickupFilterMod.LocalSkipItems.Contains(id);
        }
    }
}
