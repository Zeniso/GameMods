# Pickup Filter

Stop auto-picking up the items you choose, without changing what other players pick up.

Each player has their own list. It starts empty, and you add the items you want to leave on the ground.

## Hotkeys
- **K** - hover an item in your inventory or a chest and press K to add or remove it from your list.
- **L** - turn your filter on or off (your list is kept).

A short message in the chat area confirms each change, and items on your list show "Pickup Filter: skipped" in their tooltip. Both keys can be changed in Settings > Controls > Mods > PickupFilter.

## Chat commands (optional)
- `/pf add <item>` - leave this item on the ground (use the item name or its ObjectID, e.g. `/pf add dirt`)
- `/pf remove <item>` - pick it up again
- `/pf list` - show your list
- `/pf clear` - empty your list
- `/pf on` / `/pf off` / `/pf toggle` - turn your filter on or off (your list is kept)

## Notes
- Every player who wants to use it must install Pickup Filter and CoreLib. The server (or host) needs both too.
- Filtered items stay on the ground near you until you walk away, the same as items you drop yourself. Other players can still pick them up.
- Robot arms and conveyors are not affected.
- Your list is saved on your own computer and sent to the server when you join.

See `BUILD.md` for build notes and a test checklist.
