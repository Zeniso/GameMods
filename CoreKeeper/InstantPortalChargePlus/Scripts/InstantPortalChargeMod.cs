using System;
using System.Globalization;
using PugMod;
using UnityEngine;

namespace InstantPortalCharge
{
    /// <summary>
    /// Entry point. The actual work is done by <see cref="PortalChargeSystem"/>,
    /// which the SDK builder picks up automatically (server world only).
    /// Config uses PugMod's built-in API.Config (no CoreLib, no System.IO).
    /// </summary>
    public class InstantPortalChargeMod : IMod
    {
        public const string VERSION = "1.7.0";
        public const string NAME = "Instant Portal Charge+";

        // Config "mod" key; PugMod stores it as <ConfigId>.json in the mods config folder.
        public const string CONFIG_ID = "InstantPortalCharge";
        private const string SECTION = "General";

        /// <summary>true = portals charge instantly (default). false = use ChargeSpeedMultiplier.</summary>
        public static bool Instant = true;

        /// <summary>Used when Instant is false. 5 = portals charge 5x faster than vanilla. 1 = vanilla speed.</summary>
        public static float ChargeSpeedMultiplier = 5f;

        /// <summary>true = ancient waypoints charge instantly without a player nearby.</summary>
        public static bool InstantWaypoints = false;

        private static bool _configLoaded;

        public void EarlyInit()
        {
            LoadConfig();
            Debug.Log($"[{NAME}]: Mod version: {VERSION} | Instant={Instant}, " +
                      $"ChargeSpeedMultiplier={ChargeSpeedMultiplier.ToString(CultureInfo.InvariantCulture)}, " +
                      $"InstantWaypoints={InstantWaypoints}");
        }

        public void Init() { }

        public void Shutdown() { }

        public void ModObjectLoaded(UnityEngine.Object obj) { }

        public void Update() { }

        /// <summary>Loads config once. Missing keys are written with their defaults.</summary>
        public static void LoadConfig()
        {
            if (_configLoaded) return;
            _configLoaded = true;

            try
            {
                Instant = ReadBool("Instant", true);
                InstantWaypoints = ReadBool("InstantWaypoints", false);

                float mult = ReadFloat("ChargeSpeedMultiplier", 5f);
                if (float.IsNaN(mult) || mult < 1f) mult = 1f;
                if (mult > 1000f) mult = 1000f;
                ChargeSpeedMultiplier = mult;
            }
            catch (Exception e)
            {
                // Bad/unreadable config: keep defaults, don't break the mod.
                Instant = true;
                ChargeSpeedMultiplier = 5f;
                InstantWaypoints = false;
                Debug.LogWarning($"[{NAME}]: Could not read config, using defaults. {e.Message}");
            }
        }

        private static bool ReadBool(string key, bool defaultValue)
        {
            if (API.Config.TryGet(CONFIG_ID, SECTION, key, out string text) &&
                bool.TryParse(text.Trim(), out bool value))
            {
                return value;
            }

            API.Config.Set(CONFIG_ID, SECTION, key, defaultValue ? "true" : "false");
            return defaultValue;
        }

        private static float ReadFloat(string key, float defaultValue)
        {
            if (API.Config.TryGet(CONFIG_ID, SECTION, key, out string text) &&
                float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value))
            {
                return value;
            }

            API.Config.Set(CONFIG_ID, SECTION, key, defaultValue.ToString(CultureInfo.InvariantCulture));
            return defaultValue;
        }
    }
}
