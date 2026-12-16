# Pickup Filter 1.1.0 - build notes

Client + server mod. Every player (and the server / host) installs **Pickup Filter** and **CoreLib** (CoreLib provides the Controls menu hotkeys and the "/" chat commands).

New in 1.1.0: hotkeys. Hover an item in your inventory or a chest and press **K** to add it to or remove it from your list. Press **L** to turn your filter on or off. Both can be rebound in Settings > Controls > Mods > PickupFilter. The /pf chat commands still work as a backup.

## Build
1. Open the Core Keeper Mod SDK project.
2. Copy the `PickupFilter` folder into the SDK's `Assets` folder, so you have `Assets/PickupFilter/PickupFilter.asset`. If an older PickupFilter folder is there, replace it.
3. Make sure CoreLib is installed in the SDK project (needed to compile).
4. Select `PickupFilter.asset`. It is already set to display name "Pickup Filter", buildLinux on, dependency CoreLib (required).
5. Build the mod. Check the Console for compile errors.
6. Install it on your game and on the server / other players.

## Using it in game
- **K** - hover an item in your inventory, pouches, equipment slots or a chest and press K: the item is added to your list (you stop auto-picking it up) or removed again. A line in the chat area confirms it, e.g. "Pickup Filter: now skipping Copper Ore".
- **L** - turn your filter on or off (your list is kept).
- Hovering an item on your list shows "Pickup Filter: skipped" in its tooltip.
- Rebind: Settings > Controls > Mods tab > PickupFilter.

Presses are ignored while typing in chat, and K does nothing if no inventory or chest slot is hovered.

Backup chat commands (open chat and type):
- `/pf add <item>` - stop auto-picking this item up (name or ObjectID, e.g. `/pf add dirt` or `/pf add 400`)
- `/pf remove <item>` - pick it up again
- `/pf list` - show your list and whether the filter is on
- `/pf clear` - empty your list
- `/pf on`, `/pf off`, `/pf toggle` - turn your filter on or off (the list is kept)
- `/pf help` - show help

Each player's list starts empty. It only affects that player's own auto-pickup.

## Settings file
Your list and on/off state are saved in `PickupFilter.json` in your mods config folder:
```
{ "General": { "Enabled": "true", "SkipItems": "" } }
```
You can edit it while the game is closed. Invalid entries are skipped and logged. The hotkeys are stored with your other control bindings, not in this file.

## How it works
- Your client sends your list and on/off state to the server when you join and whenever you change it (hotkey or command).
- The server remembers each player's list separately, and finds the player from the connection that sent it.
- On both the server and your own client, right after the game's pickup system runs, an item that started flying to you (or arrived) is stopped if it is on your list. It is put in the same state as an item you just dropped, so it stays on the ground until you walk away, and other players can still pick it up.
- Robot arms, conveyors and other non-player pickups are not changed.

## Test checklist
1. Hotkey adds/removes hovered item and pickups stop: with an empty list, open your inventory, hover a dirt stack and press K. "Pickup Filter: now skipping Dirt" (or similar) appears. Close the inventory and mine dirt: dirt stays on the ground, other items are picked up. Hover dirt again and press K: "no longer skipping", and dirt is picked up again.
2. Tooltip: hover an item on your list; the tooltip shows "Pickup Filter: skipped". Items not on the list show no extra line.
3. K on an empty slot, or with nothing hovered: nothing happens.
4. Type "k" and "l" in chat: no filter change.
5. Chest: open a chest, hover an item in it, press K: it is added/removed like in your inventory.
6. L: dirt on your list is picked up again after pressing L (filter off). Press L again: filtered again.
7. Settings > Controls > Mods > PickupFilter shows both hotkeys; rebind one and check it works.
8. Join with an empty list: everything is picked up as normal.
9. `/pf add dirt` still works, and `/pf list` shows items added with K.
10. Walk away and come back: dirt is still not picked up by you.
11. A second player without dirt on their list can pick it up.
12. Leave and rejoin: your list is still there (`/pf list`).
13. Watch for flicker: the item should not jump into your inventory and back out.
