using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace SpireWatch.Mod;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    internal const string Id = "SpireWatch.Mod";

    public static void Initialize()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            return;
        }
        var modDirectory = Path.GetDirectoryName(typeof(ModEntry).Assembly.Location)
            ?? throw new InvalidOperationException("Cannot locate the browser Mod.");
        Callable.From(() =>
        {
            var overlay = new WatchPanel(tree.Root, Path.Combine(modDirectory, "viewer", "SpireWatch.Viewer.exe"));
            overlay.Mount();
        }).CallDeferred();
    }

    internal static void Log(string message) => GD.Print($"[SpireWatch] {message}");
}
