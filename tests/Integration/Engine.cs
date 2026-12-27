using System.Runtime.InteropServices;
using Godot;
using Godot.Bridge;
using Godot.NativeInterop;

namespace GodotPlugins.Game;

// Godot initializes managed callbacks here before the test scene is ready.
internal static class Main
{
    [UnmanagedCallersOnly]
    private static godot_bool InitializeFromGameProject(IntPtr handle, IntPtr callbacks, IntPtr functions, int size)
    {
        try
        {
            var resolver = new GodotDllImportResolver(handle);
            NativeLibrary.SetDllImportResolver(typeof(GodotObject).Assembly, resolver.OnResolveDllImport);
            NativeFuncs.Initialize(functions, size);
            ManagedCallbacks.Create(callbacks);
            ScriptManagerBridge.LookupScriptsInAssembly(typeof(Probe).Assembly);
            Callable.From(Probe.Run).CallDeferred();
            return godot_bool.True;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return godot_bool.False;
        }
    }
}
