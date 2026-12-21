#if HK1578_OR_OLDER
using HarmonyLib;

namespace DebugMod.Patches;

[HarmonyPatch]
public static partial class BasePatches
{
    private static TimeManager.TimeControlInstance tTimeController = new(1, TimeManager.TimeControlInstance.Type.Multiplicative);

    [HarmonyPatch(typeof(TimeController), nameof(TimeController.SetTimeScaleFactor))]
    [HarmonyPrefix]
    private static bool SetTimeScaleFactor(ref float field, float val)
    {
        // ReSharper disable once CompareOfFloatsByEqualityOperator
        if (field == val) return false;
        field = val;

        float vanillaTimescale = TimeController.SlowMotionTimeScale * TimeController.PauseTimeScale
            * TimeController.PlatformBackgroundTimeScale * TimeController.GenericTimeScale;
        tTimeController.TimeScale = vanillaTimescale < 0.01f ? 0f : vanillaTimescale;

        return false;
    }
}
#endif