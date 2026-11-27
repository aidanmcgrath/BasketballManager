using Godot;

/// <summary>
/// A thick, glowing orange border drawn just outside a control, used by Coach Johnson's tour to point at what
/// to click (see <see cref="CoachTip.Pulse"/>). It's "top level", so the control's own layout (if it's a
/// container) doesn't squeeze it inside, and it follows the control's position and size every frame.
/// Ignores clicks. Add it as a child of the control so it goes away with it.
/// </summary>
public partial class HighlightFrame : Panel
{
	private readonly Control? _target;
	private readonly int _outset;

	public HighlightFrame(Control target, int outset, int border)
	{
		_target = target;
		_outset = outset;
		TopLevel = true;
		MouseFilter = MouseFilterEnum.Ignore;
		ZIndex = 5;

		var style = new StyleBoxFlat
		{
			BgColor = Colors.Transparent,
			BorderColor = UiTheme.Accent,
			ShadowColor = UiTheme.Accent with { A = 0.6f },
			ShadowSize = 14,
			DrawCenter = false,
		};
		style.SetBorderWidthAll(border);
		style.SetCornerRadiusAll(10);
		AddThemeStyleboxOverride("panel", style);
	}

	/// <summary>Godot needs a parameterless constructor for script classes; not used directly.</summary>
	public HighlightFrame() { }

	public override void _Process(double delta)
	{
		if (_target is null || !IsInstanceValid(_target))
			return;
		GlobalPosition = _target.GlobalPosition - new Vector2(_outset, _outset);
		Size = _target.Size + new Vector2(_outset * 2, _outset * 2);
		Visible = _target.IsVisibleInTree();
	}
}
