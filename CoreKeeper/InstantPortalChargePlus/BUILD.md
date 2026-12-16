# Instant Portal Charge+ 1.7.0 (Core Keeper 1.3.x) - build notes

Based on **InstantPortalCharge 1.4.4** by limoka (MIT, https://github.com/limoka/CoreKeeperMods/tree/main/InstantPortalCharge).
Credit and the MIT license text are in `LICENSE-upstream-MIT.txt`. Keep both when you share it.

**CoreLib: NOT needed.** Config uses PugMod's built-in `API.Config`. No CoreLib reference, `dependencies: []`.

## What changed in 1.6.0
- Removed the per-event "portal charged" / "waypoint charged" log lines. Only one startup line remains:
  `[Instant Portal Charge]: Mod version: 1.6.0 | Instant=..., ChargeSpeedMultiplier=..., InstantWaypoints=...`
- Added a config file (below).
- Version 1.5.0 compiled with zero errors against the 1.3.1.2 game files, so PortalCD, WayPointCD, ObjectDataCD etc. exist.

## Config
Uses the game's own mod config system (`PugMod.API.Config`), so no CoreLib and no raw file access
(mods are sandboxed and raw `System.IO` gets rejected). The file is created with defaults on first start.

File: **`InstantPortalCharge.json`** in the mod config folder:
- Dedicated server: `Save/mods/` inside the server install folder (per the modding wiki).
- Windows client/host: the Core Keeper mods config folder in the player's local application data (under the Pugstorm/Core Keeper/Steam/<user-id>/mods path).
The exact file name (`<mod key>.json`) is based on other PugMod mods (e.g. mikufish.json); if it doesn't appear,
search the `mods` config folder for a file containing `InstantWaypoints`.
Because the mod runs on the server, **the server's copy is the one that counts**. Restart the server after editing.

```json
{
    "General": {
        "Instant": "true",
        "ChargeSpeedMultiplier": "5",
        "InstantWaypoints": "false"
    }
}
```
(Values may be stored as plain values instead of strings; both are read fine if you keep them valid.)

| Setting | Default | Meaning |
|---|---|---|
| Instant | true | Portals charge instantly (same as 1.5.0). |
| ChargeSpeedMultiplier | 5 | Only used when Instant = false. 5 = portals charge 5x faster than vanilla. 1 = vanilla speed. Clamped to 1..1000. |
| InstantWaypoints | false | false = ancient waypoints charge when a player is in range (same as before). true = all waypoints charge instantly, no player needed. |

Examples: instant portals (default). Portals 5x faster: `"Instant": "false"`. Portals 2x faster: `"Instant": "false"`, `"ChargeSpeedMultiplier": "2"`.

The multiplier only affects placed portals. Waypoints keep the behavior above.

### How the multiplier works (best effort)
The vanilla charge rate isn't known from any source I could read. So the mod doesn't assume a rate: each update it
compares a portal's charge (`ObjectDataCD.amount`) with what it was after our last update, treats any increase as the
vanilla step, and adds (multiplier - 1) x that step, keeping fractional leftovers so small steps still add up.
Result is clamped to 1200. Assumptions: the game raises `amount` over time (rather than recomputing it from a
separate timer, which would overwrite our bonus), and our system sees the game's increase between updates.
Test it in game: with Instant=false and multiplier 5, a newly placed portal should be ready in about 2 minutes instead of 10.

## Build
1. Copy the whole `InstantPortalCharge` folder to
   your Mod SDK project's `Assets/InstantPortalCharge` folder (replace the old one), open in Unity, let it import.
2. Check the Console for compile errors.
3. Build with the same Mod SDK window / Mod Builder used before.
4. Copy the build output folder into the server's `Mods` folder (replace the old InstantPortalCharge). Clients don't need it
   (`requiredOn: None`). Restart the server and look for the `Mod version: 1.6.0` line.

## New in 1.6.0, not yet compiled
- `API.Config.TryGet(mod, section, key, out string)` and `API.Config.Set(mod, section, key, string)`: used by BetterChat
  and other PugMod mods; not compiled here.
- `WithEntityAccess()` on `SystemAPI.Query`: used by 1.3-era parcew mods.
- `Dictionary<Entity, ...>`: used by several parcew mods.
- `ObjectDataCD.amount` is assumed to be a whole number that goes up over time.

## 1.7.0 - summoned minions follow on teleport (always on)
- Server-only, no new setting, no new config file. Version string is 1.7.0.
- Files: `Scripts/MinionTeleportSystem.cs` and `Scripts/MinionTeleportGuardSystems.cs`.

### Why minions vanished in the first 1.7.0 test
From the decompiled 1.3.1.2 game code (Pug.Other.dll):
- `PlayerState.Teleporting.EnterState` turns on `DisablePhysicsCD` on the player for the whole teleport
  (portal/map teleport and recall both use this state).
- `MinionHandlerSystem.TrackingJob` destroys all of a player's minions while the owner has `DisablePhysicsCD` on
  (the same check it uses for a dead owner). So in vanilla, minions disappear the moment the teleport starts,
  about 4 seconds before the player actually moves. The first 1.7.0 build never got the chance to move them.

### What 1.7.0 does now
1. `MinionTeleportGuardSystems.cs`: just before `MinionHandlerSystem` runs, players in the Teleporting state get
   `DisablePhysicsCD` switched off, and it is switched back on right after, so the minions are not destroyed.
   A dead or disconnected owner still loses minions, as in vanilla.
2. `MinionTeleportSystem.cs`: when the player lands (position jump over 12 tiles), that player's minions more than
   8 tiles away are moved next to the player (writes `LocalTransform`, like the game's own minion un-stuck code).

### Log lines to look for (Player.log on the host, or the server log)
- `[Instant Portal Charge+]: Player teleporting, keeping their minions.` - once per teleport, when it starts.
- `[Instant Portal Charge+]: Moved N minion(s) to their owner after teleport.` - when you land.

### Not compiled yet
- `PlayerStateCD.HasAnyState`, `PlayerStateEnum` (namespace `PlayerState`), `DisablePhysicsCD` and `RunSimulationSystemGroup`
  are used by other 1.3 mods. `(PlayerStateEnum)524288` is the game's Teleporting value (from TriggerUIActionsSystem).
- `[UpdateBefore/After(typeof(MinionHandlerSystem))]`: MinionHandlerSystem is a public ISystem in RunSimulationSystemGroup.
- If Unity does not include a new script in the build, check that it is inside the mod folder and reimport.
