// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.XAML;
using Robust.Shared.Utility;

namespace Content.Client._IS14.Controls;

/// <summary>Text button for IS14 consoles, including keyboard and toggle behaviour of the standard Button.</summary>
[Virtual]
public partial class IS14TextButton : Button
{
    private Color _accent = IS14Palette.Accent;
    private bool _tintBackground;

    /// <summary>Use the action's accent for its idle background as well as its interaction states.</summary>
    public bool TintBackground
    {
        get => _tintBackground;
        set
        {
            _tintBackground = value;
            DrawModeChanged();
        }
    }

    public Color Accent
    {
        get => _accent;
        set
        {
            _accent = value;
            DrawModeChanged();
        }
    }

    public Color? TextColor
    {
        get => Label.FontColorOverride;
        set => Label.FontColorOverride = value;
    }

    public IS14TextButton()
    {
        RobustXamlLoader.Load(this);
        DrawModeChanged();
    }

    protected override void DrawModeChanged()
    {
        base.DrawModeChanged();
        var accent = _accent == default ? IS14Palette.Accent : _accent;
        var (background, border) = DrawMode switch
        {
            DrawModeEnum.Pressed => (_tintBackground
                ? Color.InterpolateBetween(IS14Palette.PanelRaised, accent, 0.6f)
                : accent.WithAlpha(0.22f), accent),
            DrawModeEnum.Hover => (_tintBackground
                ? Color.InterpolateBetween(IS14Palette.PanelRaised, accent, 0.5f)
                : IS14Palette.PanelRaised, accent.WithAlpha(0.7f)),
            DrawModeEnum.Disabled => (IS14Palette.PanelRaised, IS14Palette.Border),
            _ => (_tintBackground
                ? Color.InterpolateBetween(IS14Palette.PanelRaised, accent, 0.38f)
                : IS14Palette.PanelRaised, _tintBackground ? accent.WithAlpha(0.55f) : IS14Palette.Border),
        };
        if (StyleBoxOverride is not StyleBoxFlat style)
            return;
        style.BackgroundColor = background;
        style.BorderColor = border;
        Modulate = Disabled ? new Color(1, 1, 1, 0.5f) : Color.White;
    }
}
