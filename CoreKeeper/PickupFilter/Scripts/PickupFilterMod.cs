using System.Collections.Generic;
using System.Globalization;
using CoreLib;
using CoreLib.Submodule.Command;
using PugMod;
using UnityEngine;

namespace PickupFilter
{
    /// <summary>
    /// Entry point and the local player's settings.
    /// Client + server mod (depends on CoreLib for chat commands and Controls menu hotkeys). Every player installs it.
    /// Each player's list starts empty and is saved in that player's own PickupFilter.json.
    /// </summary>
    public class PickupFilterMod : IMod
    {
        public const string VERSION = "1.1.0";
        public const string NAME = "Pickup Filter";

        // PugMod stores this as PickupFilter.json in the mods config folder.
        public const string CONFIG_ID = "PickupFilter";
        private const string SECTION = "General";
        private const string KEY_ENABLED = "Enabled";
        private const string KEY_ITEMS = "SkipItems";

        /// <summary>This player's own list (client side). The server keeps a copy per player in PickupFilterServerState.</summary>
        public static readonly HashSet<int> LocalSkipItems = new HashSet<int>();

        /// <summary>This player's on/off toggle.</summary>
        public static bool LocalEnabled = true;

        /// <summary>Set when the local settings changed and must be sent to the server again.</summary>
        public static bool LocalDirty = true;

        private static bool _configLoaded;

        public void EarlyInit()
        {
            LoadConfig();
            Debug.Log($"[{NAME}]: Mod version: {VERSION} | Enabled={LocalEnabled} | SkipItems={LocalSkipItems.Count} ids");
        }


        public void Init()
        {
            try
            {
                LoadedMod modInfo = null;
                foreach (LoadedMod m in API.ModLoader.LoadedMods)
                {
                    if (m.Handlers != null && m.Handlers.Contains(this)) { modInfo = m; break; }
                }
                if (modInfo == null)
                {
                    Debug.LogError($"[{NAME}]: Mod metadata not found, chat commands not registered.");
                    return;
                }
                CoreLibMod.LoadSubmodule(typeof(CommandModule));
                CommandModule.AddCommands(modInfo.ModId, NAME);
                // registered
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[{NAME}]: Could not register chat commands (is CoreLib installed?). {e}");
            }
            PickupFilterHotkeys.Register();
            PickupFilterHotkeys.PatchTooltip();
        }

        public void Shutdown() { }
        public void ModObjectLoaded(UnityEngine.Object obj) { }
        public void Update()
        {
            PickupFilterHotkeys.Update();
        }


        public static void LoadConfig()
        {
            if (_configLoaded) return;
            _configLoaded = true;

            try
            {
                if (API.Config.TryGet(CONFIG_ID, SECTION, KEY_ENABLED, out string enabledText) && enabledText != null)
                {
                    LocalEnabled = !enabledText.Trim().Equals("false", System.StringComparison.OrdinalIgnoreCase)
                                   && enabledText.Trim() != "0";
                }
                else
                {
                    API.Config.Set(CONFIG_ID, SECTION, KEY_ENABLED, "true");
                }

                string items = null;
                if (API.Config.TryGet(CONFIG_ID, SECTION, KEY_ITEMS, out items) && items != null)
                {
                    Parse(items, LocalSkipItems);
                }
                else
                {
                    // No default list: every player starts empty.
                    API.Config.Set(CONFIG_ID, SECTION, KEY_ITEMS, "");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[{NAME}]: Could not read config, starting with an empty list. {e.Message}");
                LocalSkipItems.Clear();
            }
            LocalDirty = true;
        }

        public static void SaveConfig()
        {
            try
            {
                API.Config.Set(CONFIG_ID, SECTION, KEY_ENABLED, LocalEnabled ? "true" : "false");
                var ids = new List<int>(LocalSkipItems);
                ids.Sort();
                API.Config.Set(CONFIG_ID, SECTION, KEY_ITEMS, string.Join(", ", ids.ConvertAll(i => i.ToString(CultureInfo.InvariantCulture)).ToArray()));
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[{NAME}]: Could not save config. {e.Message}");
            }
        }

        /// <summary>
        /// Parses a comma/semicolon/space separated list of ObjectIDs. Bad entries are skipped and logged.
        /// </summary>
        public static void Parse(string text, HashSet<int> into, bool keepExisting = false)
        {
            if (!keepExisting) into.Clear();
            if (string.IsNullOrWhiteSpace(text)) return;

            string[] parts = text.Split(new[] { ',', ';', ' ', '\t', '\n', '\r', '[', ']', '"' },
                                        System.StringSplitOptions.RemoveEmptyEntries);
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && id > 0)
                {
                    into.Add(id);
                }
                else
                {
                    Debug.LogWarning($"[{NAME}]: Ignoring invalid SkipItems entry '{p}' (use numeric ObjectIDs).");
                }
            }
        }
    }
}
