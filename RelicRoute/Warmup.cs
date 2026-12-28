using System.Reflection;
using System.Runtime.CompilerServices;
using RelicRoute.Core;
using RelicRoute.Game;

namespace RelicRoute;

// Slow work that can run beside the game. .NET ignores precompiled code in unloadable plugins, so without this the first open of the window compiles everything in one frame.
internal static class Warmup
{
    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    public static void Start() => Task.Run(() =>
    {
        try
        {
            CompileAll(typeof(Warmup).Assembly);
            CompileAll(typeof(Planner).Assembly);
            AnimaGlass.Find(Services.SigScanner);
        }
        catch (Exception e)
        {
            Diagnostics.Error(e, "warming up");
        }
    });

    private static void CompileAll(Assembly assembly)
    {
        var methods = assembly.GetTypes()
            .SelectMany(t => t.GetMembers(Declared))
            .OfType<MethodBase>()
            .Where(m => !m.IsAbstract && !m.ContainsGenericParameters && m.DeclaringType is { ContainsGenericParameters: false });
        foreach (var method in methods)
            RuntimeHelpers.PrepareMethod(method.MethodHandle);
    }
}
