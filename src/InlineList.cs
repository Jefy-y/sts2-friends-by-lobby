using Godot;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using static Godot.Control;

namespace FriendsByLobby;

// Reorder the game's buttons before layout, then use their final positions
// to draw the lobby outlines.
internal sealed class InlineList(Container list, Font? font)
{
    private const string FocusWatchedKey = "friends_by_lobby_focus";
    private static readonly SteamLobbies Lobbies = new(new GameSteamClient());
    private Control[] buttons = [];
    private Control? layer;
    private (Panel Box, int Count)[] boxes = [];
    private ScrollContainer? scroll;
    private Vector2 originalMinimum;
    private bool scrollPending, waitingForRemoval, restoreFocus;

    internal void Attach()
    {
        list.ChildEnteredTree += WatchFocus;
        list.PreSortChildren += BeforeLayout;
        list.SortChildren += AfterLayout;
        list.VisibilityChanged += VisibilityChanged;
        list.QueueSort();
    }

    // A refresh can delete the focused button. Ordinary focus changes need no recovery.
    private void WatchFocus(Node child)
    {
        if (child is not NJoinFriendButton button || button.HasMeta(FocusWatchedKey)) return;
        button.FocusExited += () =>
        {
            if (button.IsQueuedForDeletion() && list.IsVisibleInTree()) restoreFocus = true;
        };
        button.SetMeta(FocusWatchedKey, true);
    }

    private void VisibilityChanged()
    {
        if (list.IsVisibleInTree()) { list.QueueSort(); return; }
        waitingForRemoval = restoreFocus = false;
        Clear();
    }

    private void BeforeLayout()
    {
        if (!list.IsVisibleInTree()) return;
        try
        {
            var children = list.GetChildren();
            // Reordering a mixed container could move unrelated controls.
            if (children.Any(n => n is not NJoinFriendButton))
            {
                waitingForRemoval = restoreFocus = false;
                Clear();
                return;
            }
            // During a refresh, old and new buttons can coexist until the end of the frame.
            if (children.Any(n => n.IsQueuedForDeletion()))
            {
                waitingForRemoval = true;
                Clear();
                return;
            }
            if (!waitingForRemoval && children.SequenceEqual<Node>(buttons)) return;
            bool hadButtons = waitingForRemoval || buttons.Length != 0;
            waitingForRemoval = false;
            Clear();
            if (children.Count == 0)
            {
                if (hadButtons && list.GetNodeOrNull("%LoadingIndicator") is Control { Visible: false }
                    && list.GetNodeOrNull("%NoFriendsText") is Control message) message.Visible = true;
                return;
            }

            var entries = children.Cast<NJoinFriendButton>().ToArray();
            buttons = entries;
            if (!Lobbies.Available) return;
            var grouping = Grouping.Build(entries.Select(b => b.PlayerId).ToArray(), Lobbies.Read);
            if (grouping.Lobbies.Length == 0) return;
            buttons = grouping.DisplayOrder.Select(i => entries[i]).ToArray();
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i].GetIndex() != i) list.MoveChild(buttons[i], i);

            CreateOutlines(grouping.Lobbies);
        }
        catch (Exception e) { Fail(e); }
    }

    private void CreateOutlines(int[][] rooms)
    {
        // An internal layer keeps the outlines out of the game's button enumeration.
        layer = new Control
        {
            Name = "LobbyOutlines",
            MouseFilter = MouseFilterEnum.Ignore,
            AutoTranslateMode = Node.AutoTranslateModeEnum.Disabled,
            Visible = false
        };
        list.AddChild(layer, false, Node.InternalMode.Front);
        var style = new StyleBoxFlat { BgColor = new Color("102e38dc"), BorderColor = new Color("5e9092") };
        style.SetBorderWidthAll(2);
        style.SetCornerRadiusAll(14);
        boxes = rooms.Select((room, i) => MakeBox(i + 1, room.Length, style)).ToArray();
    }

    private void AfterLayout()
    {
        if (waitingForRemoval || !list.IsVisibleInTree()) return;
        try
        {
            if (restoreFocus)
            {
                restoreFocus = false;
                if (list.GetViewport().GuiGetFocusOwner() == null)
                    (buttons.FirstOrDefault() ?? list.GetNodeOrNull<Control>("%RefreshButton"))?.GrabFocus();
            }
            if (layer == null || list.Size.X <= 0 || list.Size.Y <= 0) return;
            float height = MathF.Ceiling(buttons.Sum(b => b.Size.Y));
            if (scroll != null)
            {
                scroll.ClipContents = true;
                var minimum = new Vector2(originalMinimum.X, Math.Max(originalMinimum.Y, height));
                if (list.CustomMinimumSize != minimum) list.CustomMinimumSize = minimum;
            }
            // Defer reparenting until the current layout pass finishes.
            if (height > list.Size.Y)
            {
                layer.Visible = false;
                if (scroll == null && !scrollPending && list.GetParent() is MarginContainer)
                {
                    scrollPending = true;
                    Callable.From(EnableScrolling).CallDeferred();
                }
                return;
            }
            // Outlines assume one vertical column of non-overlapping buttons.
            float bottom = 0;
            foreach (var b in buttons)
            {
                if (b.Position.Y < bottom - 0.5f || b.Size.Y <= 0) { layer.Visible = false; return; }
                bottom = b.Position.Y + b.Size.Y;
            }

            PositionOutlines();
            layer.Visible = true;
        }
        catch (Exception e) { Fail(e); }
    }

    private void PositionOutlines()
    {
        int start = 0;
        foreach (var (box, count) in boxes)
        {
            var bounds = buttons[start].GetRect();
            for (int j = 1; j < count; j++)
                bounds = bounds.Merge(buttons[start + j].GetRect());
            start += count;

            float side = Mathf.Clamp(Math.Min(bounds.Position.X, list.Size.X - bounds.End.X), 0, 176);
            box.Position = bounds.Position + new Vector2(-side, 3);
            box.Size = bounds.Size + new Vector2(2 * side, -6);
            // Hide captions that would overlap the buttons.
            foreach (Label label in box.GetChildren())
            {
                label.Visible = label.GetMinimumSize().X + 12 <= side;
                label.Position = new Vector2(label.GetIndex() == 0 ? 0 : box.Size.X - side, 0);
                label.Size = new Vector2(side, box.Size.Y);
            }
        }
    }

    private void EnableScrolling()
    {
        scrollPending = false;
        if (layer == null || !GodotObject.IsInstanceValid(list) || !list.IsVisibleInTree()
            || list.GetParent() is not MarginContainer margin || margin.GetChildCount() != 1) return;
        try
        {
            var focus = list.GetViewport().GuiGetFocusOwner();
            var owner = list.Owner;
            originalMinimum = list.CustomMinimumSize;
            scroll = new ScrollContainer
            {
                Name = "FriendsByLobbyScroll",
                FollowFocus = true,
                HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
                VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
                FocusMode = FocusModeEnum.None,
                MouseFilter = MouseFilterEnum.Pass,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill
            };
            margin.AddChild(scroll);
            // Reparenting briefly hides the list, which would clear the current groups.
            list.VisibilityChanged -= VisibilityChanged;
            list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            list.SizeFlagsVertical = SizeFlags.ExpandFill;
            list.Reparent(scroll, false);
            if (owner != null && list.Owner != owner) list.Owner = owner;
            list.VisibilityChanged += VisibilityChanged;
            if (focus != null && focus.GetParent() == list) focus.GrabFocus();
            list.QueueSort();
        }
        catch (Exception e) { Fail(e); }
    }

    private (Panel Box, int Count) MakeBox(int number, int count, StyleBoxFlat style)
    {
        var box = new Panel { Name = $"Lobby{number}", MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeStyleboxOverride("panel", style);
        layer!.AddChild(box);
        Caption($"Lobby {number}", "efc851", 26);
        Caption(count == 1 ? "1 friend" : $"{count} friends", "b6dcd8", 21);
        return (box, count);

        void Caption(string text, string color, int size)
        {
            var label = new Label
            {
                Text = text,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = MouseFilterEnum.Ignore
            };
            if (font != null) label.AddThemeFontOverride("font", font);
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", new Color(color));
            box.AddChild(label);
        }
    }

    private void Clear()
    {
        buttons = [];
        boxes = [];
        if (layer == null) return;
        list.RemoveChild(layer);
        layer.QueueFree();
        layer = null;
        if (scroll == null) return;
        scroll.ScrollVertical = 0;
        scroll.ClipContents = false;
        list.CustomMinimumSize = originalMinimum;
    }

    private void Fail(Exception e)
    {
        list.ChildEnteredTree -= WatchFocus;
        list.PreSortChildren -= BeforeLayout;
        list.SortChildren -= AfterLayout;
        list.VisibilityChanged -= VisibilityChanged;
        Clear();
        list.QueueSort();
        JoinScreen.Report(e);
    }
}
