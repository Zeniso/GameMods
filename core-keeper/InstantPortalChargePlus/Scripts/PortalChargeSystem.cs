// Based on InstantPortalCharge 1.4.4 by limoka (https://github.com/limoka/CoreKeeperMods, MIT License).
// Rewritten from Entities.ForEach to SystemAPI.Query for Core Keeper 1.3.x.
using System.Collections.Generic;
using Unity.Entities;

namespace InstantPortalCharge
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [WorldSystemFilter(WorldSystemFilterFlags.ServerSimulation)]
    public partial class PortalChargeSystem : PugSimulationSystemBase
    {
        // Values copied from the original mod: a portal counts as fully charged at 1200,
        // an ancient waypoint at 600.
        private const int PortalFullCharge = 1200;
        private const int WayPointFullCharge = 600;

        private struct ChargeTrack
        {
            /// <summary>amount as we left it last update.</summary>
            public int Last;
            /// <summary>Fractional leftover of the bonus, so small per-tick increments still add up.</summary>
            public float Carry;
            public bool Seen;
        }

        private readonly Dictionary<Entity, ChargeTrack> _tracks = new Dictionary<Entity, ChargeTrack>();
        private readonly List<Entity> _stale = new List<Entity>();
        private int _updatesSinceCleanup;

        protected override void OnCreate()
        {
            // Make sure settings are loaded even if the system starts before EarlyInit ran.
            InstantPortalChargeMod.LoadConfig();
            base.OnCreate();
        }

        protected override void OnUpdate()
        {
            bool instant = InstantPortalChargeMod.Instant;
            float multiplier = InstantPortalChargeMod.ChargeSpeedMultiplier;

            // 1) Placed portals.
            foreach (var (objectData, entity) in SystemAPI.Query<RefRW<ObjectDataCD>>()
                         .WithAll<PortalCD>()
                         .WithNone<WayPointCD, EntityDestroyedCD>()
                         .WithOptions(EntityQueryOptions.IncludeDisabledEntities)
                         .WithEntityAccess())
            {
                int amount = objectData.ValueRO.amount;
                if (amount >= PortalFullCharge) continue;

                if (instant)
                {
                    objectData.ValueRW.amount = PortalFullCharge;
                }
                else if (multiplier > 1f)
                {
                    objectData.ValueRW.amount = SpeedUp(entity, amount, multiplier, PortalFullCharge);
                }
            }

            // 2) Ancient waypoints.
            if (InstantPortalChargeMod.InstantWaypoints)
            {
                // Charge every waypoint right away, no player needed.
                foreach (var objectData in SystemAPI.Query<RefRW<ObjectDataCD>>()
                             .WithAll<WayPointCD>()
                             .WithNone<EntityDestroyedCD>()
                             .WithOptions(EntityQueryOptions.IncludeDisabledEntities))
                {
                    if (objectData.ValueRO.amount < WayPointFullCharge)
                        objectData.ValueRW.amount = WayPointFullCharge;
                }
            }
            else
            {
                // Same as upstream: charge once a player is inside activation range,
                // so undiscovered waypoints do not all light up at once.
                foreach (var (objectData, wayPoint, distance) in
                         SystemAPI.Query<RefRW<ObjectDataCD>, RefRO<WayPointCD>, RefRO<DistanceToPlayerCD>>())
                {
                    if (objectData.ValueRO.amount >= WayPointFullCharge) continue;

                    float minDistSq = distance.ValueRO.minDistanceSq;
                    if (!(minDistSq > 0) || !(minDistSq <= wayPoint.ValueRO.distanceToActivateSQ)) continue;

                    objectData.ValueRW.amount = WayPointFullCharge;
                }
            }

            CleanupTracks();
            base.OnUpdate();
        }

        /// <summary>
        /// Best-effort multiplier. We don't know the vanilla charge rate, so we measure how much
        /// the game itself raised "amount" since our last update (delta) and add (multiplier - 1) * delta.
        /// Total gain per vanilla step = delta * multiplier.
        /// </summary>
        private int SpeedUp(Entity entity, int amount, float multiplier, int max)
        {
            if (!_tracks.TryGetValue(entity, out ChargeTrack track))
            {
                // First time we see this portal: just remember where it is.
                _tracks[entity] = new ChargeTrack { Last = amount, Carry = 0f, Seen = true };
                return amount;
            }

            int delta = amount - track.Last;
            int result = amount;

            // Only boost when the game raised the charge. A drop or no change means no boost.
            if (delta > 0)
            {
                float bonus = (multiplier - 1f) * delta + track.Carry;
                int add = (int)bonus;
                track.Carry = bonus - add;

                result = amount + add;
                if (result > max) result = max;
                if (result < amount) result = amount;
            }
            else
            {
                track.Carry = 0f;
            }

            track.Last = result;
            track.Seen = true;
            _tracks[entity] = track;
            return result;
        }

        /// <summary>Drop tracking for portals that no longer exist, about once a minute.</summary>
        private void CleanupTracks()
        {
            if (++_updatesSinceCleanup < 3600 || _tracks.Count == 0) return;
            _updatesSinceCleanup = 0;

            _stale.Clear();
            foreach (var kv in _tracks)
            {
                if (!kv.Value.Seen) _stale.Add(kv.Key);
            }
            foreach (var e in _stale) _tracks.Remove(e);

            var keys = new List<Entity>(_tracks.Keys);
            foreach (var k in keys)
            {
                var t = _tracks[k];
                t.Seen = false;
                _tracks[k] = t;
            }
        }
    }
}
