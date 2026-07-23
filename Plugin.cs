using System;
using System.Reflection;
using BepInEx;
using HarmonyLib;

namespace DSPNestedMoons
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess("DSPGAME.exe")]
    [BepInDependency(DspAddPlanetGuid, DspAddPlanetMinimumVersion)]
    [BepInIncompatibility("dsp.galactic-scale.2")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "Zincon.DSPNestedMoons";
        public const string PluginName = "mooooooon";
        public const string PluginVersion = "1.0.2";
        public const string DspAddPlanetGuid = "Zincon.DSPAddPlanetMoon2Patch";
        public const string DspAddPlanetMinimumVersion = "3.0.15";

        private Harmony harmony;

        private void Awake()
        {
            try
            {
                StarGenerationPatch.ValidateTarget();
                DspAddPlanetCompatibility.Initialize();

                harmony = new Harmony(PluginGuid);
                harmony.PatchAll(typeof(StarGenerationPatch));

                Logger.LogInfo(
                    $"{PluginName} {PluginVersion} loaded. " +
                    "Natural recursive moon generation is enabled for new universes.");
            }
            catch (Exception exception)
            {
                harmony?.UnpatchSelf();
                harmony = null;
                Logger.LogError($"Failed to enable recursive moon generation:\n{exception}");
            }
        }

        private void OnDestroy()
        {
            harmony?.UnpatchSelf();
            harmony = null;
        }

        internal static class DspAddPlanetCompatibility
        {
            private static object pluginInstance;
            private static FieldInfo orderedPoseUpdateField;

            internal static void Initialize()
            {
                Type pluginType = AccessTools.TypeByName("DSPAddPlanet.Plugin");
                if (pluginType == null)
                {
                    throw new TypeLoadException(
                        $"DSPAddPlanet.Plugin was not found. {PluginName} requires " +
                        $"{DspAddPlanetGuid} {DspAddPlanetMinimumVersion} or newer.");
                }

                PropertyInfo instanceProperty = AccessTools.Property(pluginType, "Instance");
                orderedPoseUpdateField = AccessTools.Field(pluginType, "needsOrderedPoseUpdate");
                pluginInstance = instanceProperty?.GetValue(null, null);

                if (pluginInstance == null || orderedPoseUpdateField == null ||
                    orderedPoseUpdateField.FieldType != typeof(bool))
                {
                    throw new MissingMemberException(
                        "The installed DSPAddPlanet recursive-pose compatibility contract has changed.");
                }
            }

            internal static void RequireOrderedPoseUpdates()
            {
                orderedPoseUpdateField.SetValue(pluginInstance, true);
            }
        }
    }
}
