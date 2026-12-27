using Godot;
using static Godot.Control;

namespace FriendsByLobby;

internal sealed class LobbyBox
{
    private readonly Panel panel;
    private readonly Label lobby;
    private readonly Label friends;
    private readonly int number;
    internal int Count { get; }

    internal LobbyBox(Control layer, int number, int count, StyleBoxFlat style)
    {
        this.number = number;
        Count = count;
        panel = new Panel { Name = $"Lobby{number}", MouseFilter = MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", style);
        layer.AddChild(panel);
        lobby = CreateLabel("efc851", 26);
        friends = CreateLabel("b6dcd8", 21);
    }

    private Label CreateLabel(string color, int size)
    {
        var label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", new Color(color));
        panel.AddChild(label);
        return label;
    }

    internal void SetCaptions(string language, Font font)
    {
        (lobby.Text, friends.Text) = LobbyText.Captions(language, number, Count);
        lobby.AddThemeFontOverride("font", font);
        friends.AddThemeFontOverride("font", font);
    }

    internal void Layout(Rect2 bounds, float listWidth)
    {
        float side = Mathf.Clamp(Math.Min(bounds.Position.X, listWidth - bounds.End.X), 0, 176);
        panel.Position = bounds.Position + new Vector2(-side, 3);
        panel.Size = bounds.Size + new Vector2(2 * side, -6);
        Place(lobby, 0);
        Place(friends, panel.Size.X - side);

        void Place(Label label, float x)
        {
            // Hide captions that would overlap the buttons.
            label.Visible = label.GetMinimumSize().X + 12 <= side;
            label.Position = new Vector2(x, 0);
            label.Size = new Vector2(side, panel.Size.Y);
        }
    }
}
