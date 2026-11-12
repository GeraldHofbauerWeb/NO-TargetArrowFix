using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;

namespace NOTargetArrowFix
{
    // Fixes the HUD arrow that points to an off-screen target (and the airbase
    // markers pinned to the screen edge), which points the wrong way whenever the
    // target is more than 90° from where you look. See EdgePin for the why.
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInProcess("NuclearOption.exe")]
    public class Plugin : BaseUnityPlugin
    {
        internal static BepInEx.Logging.ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> AsternDeg;
        internal static ConfigEntry<float> HysteresisDeg;

        private void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Enabled", true,
                "Use the corrected arrow. Off = the game's original behaviour (for comparison).");
            AsternDeg = Config.Bind("General", "AsternConeDegrees", 10f,
                new ConfigDescription("Within this angle of straight behind you, the arrow sits at the side of the shorter turn.",
                    new AcceptableValueRange<float>(0f, 45f)));
            HysteresisDeg = Config.Bind("General", "HysteresisDegrees", 3f,
                new ConfigDescription("How far past straight behind a target must move before the arrow switches sides.",
                    new AcceptableValueRange<float>(0f, 20f)));

            Harmony.CreateAndPatchAll(typeof(Patches), MyPluginInfo.PLUGIN_GUID);
            Log.LogInfo("Patched HUDFunctions.PinToScreenEdge");
        }
    }
}
