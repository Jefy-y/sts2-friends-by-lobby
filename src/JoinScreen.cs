using System.Reflection;
using Godot;
using HarmonyLib;

namespace FriendsByLobby;

// Resolve the hook at runtime so incompatible Join screens can skip the patch.
[HarmonyPatch]
internal static class JoinScreen
{
    private const string AttachedKey = "friends_by_lobby_attached";
    private const string Menu = "MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.";
    // DeclaredOnly prevents patching a shared base method if the screen drops its override.
    private static readonly MethodInfo? Ready = Type.GetType(Menu + "NJoinFriendScreen, sts2")?
        .GetMethod(nameof(Node._Ready), BindingFlags.Instance | BindingFlags.Public
            | BindingFlags.DeclaredOnly, Type.EmptyTypes);

    [HarmonyPrepare]
    private static bool Prepare() => Ready?.ReturnType == typeof(void)
        && typeof(Control).IsAssignableFrom(Ready.DeclaringType)
        && Type.GetType(Menu + "NJoinFriendButton, sts2")?.GetProperty("PlayerId")?.PropertyType == typeof(ulong);

    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() => Ready!;

    [HarmonyPostfix]
    private static void Postfix(Control __instance)
    {
        try
        {
            if (__instance.GetNodeOrNull("%ButtonContainer") is not Container list
                || list.HasMeta(AttachedKey)) return;
            var font = __instance.GetNodeOrNull<Label>("TitleLabel")?.GetThemeFont("font");
            new InlineList(list, font).Attach();
            list.SetMeta(AttachedKey, true);
        }
        catch (Exception e) { Report(e); }
    }

    internal static void Report(Exception e) =>
        GD.PrintErr($"[FriendsByLobby] Using the game layout ({e.GetType().Name}).");
}
