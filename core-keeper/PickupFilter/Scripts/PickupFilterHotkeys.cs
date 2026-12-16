using System;
using System.Collections.Generic;
using System.Reflection;
using CoreLib;
using CoreLib.Submodule.ControlMapping;
using CoreLib.Submodule.Localization;
using HarmonyLib;
using Rewired;
using UnityEngine;

namespace PickupFilter
{
    /// <summary>
    /// Hotkeys (CoreLib ControlMapping module, so they show up in Settings > Controls under the "Mods" tab,
    /// category PickupFilter, and can be rebound there):
    ///   K          hover an inventory / chest slot and press K to add or remove that item from your list
    ///   L          turn your whole filter on or off
    /// Presses are ignored while typing in chat or another text field.
    /// </summary>
    public static class PickupFilterHotkeys
    {
        public const string CATEGORY = "PickupFilter";
        public const string ACTION_TOGGLE_ITEM = "PickupFilterToggleItem";
        public const string ACTION_TOGGLE_FILTER = "PickupFilterToggleFilter";

        private static bool _registered;
        private static Player _rewiredPlayer;
        private static bool _harmonyPatched;

        // Reflection handles for the chat window's private message helpers (same approach CoreLib uses
        // to print command replies in chat).
        private static MethodInfo _allocPugText;
        private static MethodInfo _addPugText;

        public static void Register()
        {
            if (_registered) return;
            _registered = true;
            try
            {
                CoreLibMod.LoadSubmodule(typeof(ControlMappingModule));
                int categoryId = ControlMappingModule.AddNewCategory(CATEGORY);
                ControlMappingModule.AddKeyboardBind(ACTION_TOGGLE_ITEM, KeyboardKeyCode.K, categoryId: categoryId);
                ControlMappingModule.AddKeyboardBind(ACTION_TOGGLE_FILTER, KeyboardKeyCode.L, categoryId: categoryId);
            }
            catch (Exception e)
            {
                Debug.LogError($"[{PickupFilterMod.NAME}]: Could not register hotkeys (is CoreLib installed?). {e}");
            }

            try
            {
                CoreLibMod.LoadSubmodule(typeof(LocalizationModule));
                AddTerm("ControlMapper/" + ACTION_TOGGLE_ITEM, "Pickup Filter: add/remove hovered item");
                AddTerm("ControlMapper/" + ACTION_TOGGLE_FILTER, "Pickup Filter: turn filter on/off");
                AddTerm("ControlMapper/" + CATEGORY + "Description", "Pickup Filter");
                AddTerm("ControlMapper/ModsCategory", "Mods");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{PickupFilterMod.NAME}]: Could not add Controls menu labels. {e.Message}");
            }
        }

        private static void AddTerm(string term, string english)
        {
            try { LocalizationModule.AddTerm(term, english); }
            catch (ArgumentException) { /* already added (e.g. "Mods" by another mod) */ }
        }

        public static void PatchTooltip()
        {
            if (_harmonyPatched) return;
            _harmonyPatched = true;
            try
            {
                new Harmony("PickupFilter.tooltip").PatchAll(typeof(PickupFilterTooltipPatch).Assembly);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[{PickupFilterMod.NAME}]: Tooltip line not available. {e.Message}");
            }
        }

        /// <summary>Called every frame from the mod's Update (client and server; does nothing without a local player).</summary>
        public static void Update()
        {
            if (Manager.main == null || Manager.main.player == null || Manager.ui == null || Manager.input == null) return;

            if (_rewiredPlayer == null)
            {
                if (ReInput.players == null) return;
                _rewiredPlayer = ReInput.players.GetPlayer(0);
                if (_rewiredPlayer == null) return;
            }

            bool itemPressed, filterPressed;
            try
            {
                itemPressed = _rewiredPlayer.GetButtonDown(ACTION_TOGGLE_ITEM);
                filterPressed = _rewiredPlayer.GetButtonDown(ACTION_TOGGLE_FILTER);
            }
            catch (Exception)
            {
                return; // binds not registered
            }
            if (!itemPressed && !filterPressed) return;

            // Don't react while typing in chat or another text field (or on the frame it was closed).
            if (Manager.input.textInputIsActive || Manager.input.textInputWasActiveThisFrame) return;

            PickupFilterMod.LoadConfig();

            if (filterPressed)
            {
                PickupFilterMod.LocalEnabled = !PickupFilterMod.LocalEnabled;
                PickupFilterMod.LocalDirty = true;
                PickupFilterMod.SaveConfig();
                ShowMessage(PickupFilterMod.LocalEnabled ? "Pickup Filter: on" : "Pickup Filter: off (your list is kept)");
            }

            if (itemPressed)
            {
                ToggleHoveredItem();
            }
        }

        private static void ToggleHoveredItem()
        {
            InventorySlotUI slot = Manager.ui.currentSelectedUIElement as InventorySlotUI;
            if (slot == null || !IsInventoryOrChestSlot(slot)) return;

            ContainedObjectsBuffer contained = slot.GetContainedObject();
            int id = (int)contained.objectData.objectID;
            if (id == 0) return; // empty slot

            string name = ItemName(contained, id);
            bool nowSkipped;
            if (PickupFilterMod.LocalSkipItems.Contains(id))
            {
                PickupFilterMod.LocalSkipItems.Remove(id);
                nowSkipped = false;
            }
            else
            {
                PickupFilterMod.LocalSkipItems.Add(id);
                nowSkipped = true;
            }
            PickupFilterMod.LocalDirty = true;
            PickupFilterMod.SaveConfig();

            string msg = nowSkipped
                ? $"Pickup Filter: now skipping {name}"
                : $"Pickup Filter: no longer skipping {name}";
            if (nowSkipped && !PickupFilterMod.LocalEnabled)
                msg += " (filter is off)";
            ShowMessage(msg);
        }

        /// <summary>Player inventory (incl. hotbar), pouches, equipment slots and chest-type inventories.</summary>
        public static bool IsInventoryOrChestSlot(SlotUIBase slot)
        {
            switch (slot.slotType)
            {
                case ItemSlotsUIType.PlayerInventorySlot:
                case ItemSlotsUIType.PouchInventorySlot:
                case ItemSlotsUIType.ChestSlot:
                case ItemSlotsUIType.HelmSlot:
                case ItemSlotsUIType.BreastSlot:
                case ItemSlotsUIType.PantsSlot:
                case ItemSlotsUIType.NecklaceSlot:
                case ItemSlotsUIType.RingSlot1:
                case ItemSlotsUIType.RingSlot2:
                case ItemSlotsUIType.OffhandSlot:
                case ItemSlotsUIType.BagSlot:
                case ItemSlotsUIType.PetSlot:
                case ItemSlotsUIType.LanternSlot:
                    return true;
                default:
                    return false;
            }
        }

        public static string ItemName(ContainedObjectsBuffer contained, int id)
        {
            try
            {
                TextAndFormatFields n = PlayerController.GetObjectName(contained, true);
                if (n != null && !string.IsNullOrEmpty(n.text))
                {
                    string s = PugText.ProcessText(n.text, n.formatFields, !n.dontLocalize, !n.dontLocalizeFormatFields);
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            catch (Exception) { }
            return ((ObjectID)id).ToString();
        }

        /// <summary>Prints a short line in the chat/notification area, like a /pf reply.</summary>
        public static void ShowMessage(string text)
        {
            try
            {
                ChatWindow chat = Manager.ui.chatWindow;
                if (chat == null) { Debug.Log($"[{PickupFilterMod.NAME}]: {text}"); return; }

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                if (_allocPugText == null) _allocPugText = typeof(ChatWindow).GetMethod("AllocPugText", flags);
                if (_addPugText == null) _addPugText = typeof(ChatWindow).GetMethod("AddPugText", flags);
                if (_allocPugText == null || _addPugText == null)
                {
                    Debug.Log($"[{PickupFilterMod.NAME}]: {text}");
                    return;
                }

                object[] args = { ChatWindow.MessageTextType.Sent, null, null };
                PugText pugText = _allocPugText.Invoke(chat, args) as PugText;
                PugTextEffectMaxFade fade = args[1] as PugTextEffectMaxFade;
                if (pugText == null) { Debug.Log($"[{PickupFilterMod.NAME}]: {text}"); return; }

                pugText.Render(text);
                if (fade != null) fade.FadeOut();
                _addPugText.Invoke(chat, new object[] { ChatWindow.MessageTextType.Sent, pugText });
            }
            catch (Exception e)
            {
                Debug.Log($"[{PickupFilterMod.NAME}]: {text} (could not show in chat: {e.Message})");
            }
        }
    }

    /// <summary>Adds "Pickup Filter: skipped" to the tooltip of an inventory/chest item on your list.</summary>
    [HarmonyPatch(typeof(InventorySlotUI), nameof(InventorySlotUI.GetHoverDescription))]
    public static class PickupFilterTooltipPatch
    {
        [HarmonyPostfix]
        public static void Postfix(InventorySlotUI __instance, ref List<TextAndFormatFields> __result)
        {
            try
            {
                if (__instance == null || !PickupFilterHotkeys.IsInventoryOrChestSlot(__instance)) return;
                ContainedObjectsBuffer contained = __instance.GetContainedObject();
                int id = (int)contained.objectData.objectID;
                if (id == 0 || !PickupFilterMod.LocalSkipItems.Contains(id)) return;

                var line = new TextAndFormatFields
                {
                    text = PickupFilterMod.LocalEnabled ? "Pickup Filter: skipped" : "Pickup Filter: on your list (filter off)",
                    dontLocalize = true
                };
                if (__result == null)
                {
                    __result = new List<TextAndFormatFields> { line };
                }
                else
                {
                    // Copy so a list the game reuses is never modified.
                    __result = new List<TextAndFormatFields>(__result) { line };
                }
            }
            catch (Exception) { }
        }
    }
}
