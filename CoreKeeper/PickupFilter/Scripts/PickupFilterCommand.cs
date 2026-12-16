using System.Collections.Generic;
using System.Globalization;
using CoreLib.Submodule.Command.Data;
using CoreLib.Submodule.Command.Interface;
using CoreLib.Submodule.Command.Util;

namespace PickupFilter
{
    /// <summary>
    /// Client chat commands (CoreLib, prefix "/"):
    ///   /pf add &lt;item name or id&gt;     /pf remove &lt;item name or id&gt;
    ///   /pf list                          /pf clear
    ///   /pf on | /pf off | /pf toggle
    ///   /pf help
    /// Changes are saved to this player's PickupFilter.json and synced to the server.
    /// </summary>
    public class PickupFilterCommand : IClientCommandHandler
    {
        public string[] GetTriggerNames()
        {
            return new[] { "pf", "pickupfilter" };
        }

        public string GetDescription()
        {
            return Help();
        }

        private static string Help()
        {
            return "Pickup Filter commands:
" +
                   "/pf add <item> - stop auto-picking up this item
" +
                   "/pf remove <item> - pick it up again
" +
                   "/pf list - show your list
" +
                   "/pf clear - empty your list
" +
                   "/pf on | off | toggle - turn your filter on or off
" +
                   "Items can be names (e.g. /pf add dirt) or ObjectIDs.";
        }

        public CommandOutput Execute(string[] parameters)
        {
            PickupFilterMod.LoadConfig();
            if (parameters == null || parameters.Length == 0) return List();

            string sub = parameters[0].ToLowerInvariant();
            switch (sub)
            {
                case "add":
                    return Change(parameters, true);
                case "remove":
                case "rm":
                case "delete":
                    return Change(parameters, false);
                case "list":
                    return List();
                case "clear":
                    PickupFilterMod.LocalSkipItems.Clear();
                    Changed();
                    return "Pickup Filter: list cleared.";
                case "on":
                    PickupFilterMod.LocalEnabled = true;
                    Changed();
                    return "Pickup Filter: on.";
                case "off":
                    PickupFilterMod.LocalEnabled = false;
                    Changed();
                    return "Pickup Filter: off (your list is kept).";
                case "toggle":
                    PickupFilterMod.LocalEnabled = !PickupFilterMod.LocalEnabled;
                    Changed();
                    return "Pickup Filter: " + (PickupFilterMod.LocalEnabled ? "on." : "off (your list is kept).");
                default:
                    return new CommandOutput(Help(), CommandStatus.Info);
            }
        }

        private static void Changed()
        {
            PickupFilterMod.LocalDirty = true;
            PickupFilterMod.SaveConfig();
        }

        private static CommandOutput Change(string[] parameters, bool add)
        {
            if (parameters.Length < 2)
                return new CommandOutput("Usage: /pf " + (add ? "add" : "remove") + " <item name or id>", CommandStatus.Error);

            string name = string.Join(" ", parameters, 1, parameters.Length - 1).Trim().ToLowerInvariant();
            int id;
            if (int.TryParse(name, NumberStyles.Integer, CultureInfo.InvariantCulture, out int numeric))
            {
                if (numeric <= 0) return new CommandOutput($"'{name}' is not a valid ObjectID.", CommandStatus.Error);
                id = numeric;
            }
            else
            {
                CommandOutput parse = CommandUtil.ParseItemName(name, out ObjectID objectID);
                if (objectID == ObjectID.None)
                    return new CommandOutput(string.IsNullOrEmpty(parse.feedback) ? $"No item named '{name}' found." : parse.feedback, CommandStatus.Error);
                id = (int)objectID;
            }

            if (add)
            {
                if (!PickupFilterMod.LocalSkipItems.Add(id))
                    return $"Pickup Filter: {name} ({id}) is already on your list.";
                Changed();
                return $"Pickup Filter: added {name} ({id}).";
            }

            if (!PickupFilterMod.LocalSkipItems.Remove(id))
                return $"Pickup Filter: {name} ({id}) is not on your list.";
            Changed();
            return $"Pickup Filter: removed {name} ({id}).";
        }

        private static CommandOutput List()
        {
            var ids = new List<int>(PickupFilterMod.LocalSkipItems);
            ids.Sort();
            string state = PickupFilterMod.LocalEnabled ? "on" : "off";
            if (ids.Count == 0) return $"Pickup Filter is {state}. Your list is empty. Use /pf add <item>.";
            return $"Pickup Filter is {state}. Your list ({ids.Count}): " + string.Join(", ", ids.ConvertAll(i => i.ToString(CultureInfo.InvariantCulture)).ToArray());
        }
    }
}
