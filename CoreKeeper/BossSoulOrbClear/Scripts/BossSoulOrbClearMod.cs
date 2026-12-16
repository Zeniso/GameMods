using PugMod;
using UnityEngine;

namespace BossSoulOrbClear
{
    /// <summary>
    /// Entry point. The work is done by <see cref="BossSoulOrbClearSystem"/> (server world only).
    /// Server-side only, no CoreLib, no config.
    /// </summary>
    public class BossSoulOrbClearMod : IMod
    {
        public const string VERSION = "1.0.0";
        public const string NAME = "Boss Soul Orb Clear";

        public void EarlyInit()
        {
            Debug.Log($"[{NAME}]: Mod version: {VERSION}");
        }

        public void Init() { }

        public void Shutdown() { }

        public void ModObjectLoaded(UnityEngine.Object obj) { }

        public void Update() { }
    }
}
