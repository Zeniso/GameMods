# Instant Portal Charge+ 1.7.0

Portals charge instantly (or faster, your choice). Server-side only, no CoreLib needed. Updated for Core Keeper 1.3.1.2.

An updated version of limoka's Instant Portal Charge, rebuilt for Core Keeper 1.3.1.2 with a config file.

## What it does
- Placed portals are charged instantly.
- Optional: portals charge faster instead of instantly (you pick the speed).
- Optional: ancient waypoints charge instantly without a player nearby.
- Your summoned minions come with you when you teleport (portal, waypoint or anything else). Always on.

## Requirements
- No CoreLib or other mods needed.
- Server-side only. Players don't need to install it to join.

## Settings
The first time the server starts, the mod creates one small config file per setting in mods/InstantPortalCharge/ inside the server's data folder (e.g. General-Instant.json). Stop the server, change the value in the file, then start it again.
- Instant (default true): portals charge instantly.
- ChargeSpeedMultiplier (default 5): only used when Instant is false. 1 is vanilla speed, 5 is five times faster.
- InstantWaypoints (default false): when true, ancient waypoints charge instantly with no player nearby.

## Changes from the original
- Updated for Core Keeper 1.3.1.2.
- Added the config file.
- Removed the log spam each time a portal charged.
- 1.7.0: summoned minions now follow you when you teleport.

## Credits
Based on Instant Portal Charge by limoka (https://github.com/limoka/CoreKeeperMods), MIT license. The original license is included in `LICENSE-upstream-MIT.txt`.

See `BUILD.md` for build notes.
