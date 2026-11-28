using System.Collections;
using System.Reflection;

namespace DebugMod.Helpers;

#nullable enable

internal static class Polyfills
{
    private static readonly MethodInfo hcDieMethod = typeof(HeroController).GetMethod(nameof(HeroController.Die), BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static readonly bool hcDieTakesBool = hcDieMethod.GetParameters()[1].ParameterType == typeof(bool);

    internal static void HeroController_Die()
    {
        IEnumerator coro = (IEnumerator)hcDieMethod.Invoke(HeroController.instance, [false, hcDieTakesBool ? false : 0]);
        HeroController.instance.StartCoroutine(coro);
    }
}
