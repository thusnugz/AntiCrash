using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AntiCrash
{
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.anticrash.anticrash";
        public const string Name = "AntiCrash";
        public const string Version = "1.0.0";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> EnabledConfig;

        private void Awake()
        {
            Log = Logger;
            EnabledConfig = Config.Bind("General", "Enabled", true,
                "Block known crash packets (bad RPC params, forged instantiates, broken voice streams).");

            Core.Enabled = EnabledConfig.Value;

            var harmony = new Harmony(Guid);
            Core.Apply(harmony);

            Log.LogInfo($"{Name} loaded - {Core.PatchCount} guards active.");
        }

        private void Update()
        {
            if (Core.Enabled != EnabledConfig.Value)
                Core.Enabled = EnabledConfig.Value;

            Gui.Update();
        }

        private void OnGUI()
        {
            Gui.Draw();
        }
    }
}
