using System;
using System.Collections.Generic;
using Godot;

/// <summary>Where on the screen a <see cref="CoachTip"/> sits.</summary>
public enum TipCorner
{
	TopRight,
	MiddleRight,
	BottomRight,
	BottomLeft,

	/// <summary>The middle of the screen, for big tips that take over most of it.</summary>
	Center,
}

/// <summary>
/// A small floating panel with Coach Johnson's picture and a line of advice, laid over a normal screen
/// (used by the first-game tour). It can pulse the control he wants the user to click, be collapsed to
/// a small tab so it's not in the way, and has a "Skip tour" link.
/// </summary>
public partial class CoachTip : PanelContainer
{
	private const string AssetsPath = "res://Scripts/Assets/";
	private const int Margin = 20;

	private static readonly Color PulseColor = new(1f, 0.72f, 0.4f);

	private readonly List<(Control Target, Tween Tween, Control Frame)> _highlights = new();
	private Control _body = null!;
	private Button _hideButton = null!;
	private TipCorner _corner;

	/// <summary>
	/// Shows a tip on <paramref name="screen"/> (replacing any tip already there).
	/// </summary>
	/// <param name="width">Panel width. Narrow tips (under 320) stack the picture above the text.</param>
	/// <param name="buttonText">Optional button (e.g. "Next"); null when the user moves on by doing something on the screen.</param>
	/// <param name="allowSkip">Shows a "Skip tour" link (only offered at the start of the tour).</param>
	/// <param name="onSkip">Runs after "Skip tour" ends the tour (the tip is already gone).</param>
	/// <param name="fontSize">Size of his line (the name is a bit smaller).</param>
	/// <param name="imageSize">Size of his picture (side-by-side tips only); defaults to 100 x 120.</param>
	public static CoachTip Show(Control screen, TipCorner corner, int width, string imageFile, string text,
		string? buttonText = null, Action? onButton = null, bool allowSkip = false, Action? onSkip = null,
		int fontSize = 15, Vector2? imageSize = null)
	{
		foreach (var child in screen.GetChildren())
		{
			if (child is CoachTip old)
			{
				screen.RemoveChild(old);
				old.QueueFree();
			}
		}

		var tip = new CoachTip();
		tip.Build(corner, width, imageFile, text, buttonText, onButton, allowSkip, onSkip, fontSize, imageSize ?? new Vector2(100, 120));
		screen.AddChild(tip);
		return tip;
	}

	/// <summary>Removes the tip from <paramref name="screen"/>, if there is one.</summary>
	public static void Clear(Control screen)
	{
		foreach (var child in screen.GetChildren())
		{
			if (child is CoachTip tip)
			{
				screen.RemoveChild(tip);
				tip.QueueFree();
			}
		}
	}

	/// <summary>Makes <paramref name="target"/> glow on and off while the tip is up, to show what to click.</summary>
	public CoachTip Highlight(Control? target)
	{
		if (target is null)
			return this;
		var (tween, frame) = Pulse(target);
		_highlights.Add((target, tween, frame));
		return this;
	}

	/// <summary>How far the glowing frame sits outside the highlighted control, and its border width.</summary>
	private const int FrameOutset = 6;
	private const int FrameBorder = 4;

	/// <summary>
	/// Makes <paramref name="target"/> stand out (the same effect tips use), with no tip shown: a thick, glowing
	/// orange frame around it that fades in and out, while the control itself flashes brighter and warmer. It
	/// keeps going until the target leaves the screen.
	/// </summary>
	public static (Tween Tween, Control Frame) Pulse(Control target)
	{
		var frame = new HighlightFrame(target, FrameOutset, FrameBorder) { Modulate = Colors.Transparent };
		target.AddChild(frame); // freed along with the target

		// Frame and control pulse together: the frame fades in fully as the control brightens, then both ease
		// back. Only the control's own drawing is tinted (self-modulate), so the frame keeps its full color.
		var tween = target.CreateTween().SetLoops();
		tween.TweenProperty(frame, "modulate", Colors.White, 0.5).SetTrans(Tween.TransitionType.Sine);
		tween.Parallel().TweenProperty(target, "self_modulate", PulseColor, 0.5).SetTrans(Tween.TransitionType.Sine);
		tween.TweenProperty(frame, "modulate", Colors.White with { A = 0.25f }, 0.5).SetTrans(Tween.TransitionType.Sine);
		tween.Parallel().TweenProperty(target, "self_modulate", Colors.White, 0.5).SetTrans(Tween.TransitionType.Sine);
		return (tween, frame);
	}


	public override void _ExitTree()
	{
		foreach (var (target, tween, frame) in _highlights)
		{
			tween.Kill();
			if (IsInstanceValid(frame))
				frame.QueueFree();
			if (IsInstanceValid(target))
				target.SelfModulate = Colors.White;
		}
		_highlights.Clear();
	}

	private void Build(TipCorner corner, int width, string imageFile, string text,
		string? buttonText, Action? onButton, bool allowSkip, Action? onSkip, int fontSize, Vector2 imageSize)
	{
		var style = UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 12, paddingHorizontal: 16, paddingVertical: 14, border: UiTheme.Border);
		style.BorderColor = UiTheme.Accent;
		style.SetBorderWidthAll(2);
		style.ShadowColor = new Color(0, 0, 0, 0.5f);
		style.ShadowSize = 12;
		AddThemeStyleboxOverride("panel", style);
		CustomMinimumSize = new Vector2(width, 0);
		ZIndex = 10;
		_corner = corner;
		Place(corner);

		var outer = new VBoxContainer();
		outer.AddThemeConstantOverride("separation", 8);
		AddChild(outer);

		// Title row: his name, and a Hide/Show toggle that collapses the tip to just this row.
		var titleRow = new HBoxContainer();
		outer.AddChild(titleRow);
		var name = UiTheme.CreateLabel("Coach Johnson", fontSize, UiTheme.Accent);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		titleRow.AddChild(name);
		_hideButton = SmallButton("Hide", UiTheme.MutedText);
		_hideButton.Pressed += ToggleCollapsed;
		titleRow.AddChild(_hideButton);

		bool stacked = width < 320;
		Container content = stacked ? new VBoxContainer() : new HBoxContainer();
		content.AddThemeConstantOverride("separation", 12);
		outer.AddChild(content);
		_body = content;

		var image = new TextureRect
		{
			Texture = GD.Load<Texture2D>(AssetsPath + imageFile),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			CustomMinimumSize = stacked ? new Vector2(0, 110) : imageSize,
			SizeFlagsVertical = SizeFlags.ShrinkBegin,
		};
		content.AddChild(image);

		// Centered next to a big picture; at the top next to a small one.
		var textBox = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = imageSize.Y >= 200 ? SizeFlags.ShrinkCenter : SizeFlags.Fill,
		};
		textBox.AddThemeConstantOverride("separation", 14);
		content.AddChild(textBox);

		int textWidth = stacked ? width - 32 : width - 32 - (int)imageSize.X - 12;
		textBox.AddChild(UiTheme.CreateWrappedLabel(text, textWidth, fontSize));

		var buttons = new HBoxContainer();
		buttons.AddThemeConstantOverride("separation", 10);
		textBox.AddChild(buttons);

		if (allowSkip)
		{
			var skip = SmallButton("Skip tour", UiTheme.MutedText);
			skip.Pressed += () => ConfirmPopup.Show(GetParent() ?? this, "Skip the Tour?",
				"Coach Johnson won't show you around the rest of the main screens. (He'll still pop in when new things come up.)",
				confirmText: "Skip Tour", cancelText: "Keep Going",
				onConfirm: () =>
				{
					Tutorial.Finish();
					QueueFree();
					onSkip?.Invoke();
				});
			buttons.AddChild(skip);
		}
		buttons.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

		if (buttonText is not null)
		{
			var button = new Button { Text = buttonText, CustomMinimumSize = new Vector2(110, 36) };
			button.AddThemeFontSizeOverride("font_size", Math.Max(16, fontSize - 2));
			button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 4));
			button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.Accent.Lightened(0.1f), cornerRadius: 4));
			button.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.Accent.Darkened(0.1f), cornerRadius: 4));
			button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
			button.AddThemeColorOverride("font_color", Colors.Black);
			button.AddThemeColorOverride("font_hover_color", Colors.Black);
			button.AddThemeColorOverride("font_pressed_color", Colors.Black);
			if (onButton is not null)
				button.Pressed += onButton;
			buttons.AddChild(button);
		}
	}

	/// <summary>
	/// Pins the tip to a corner. The anchors sit on the corner and the panel grows away from it, so it
	/// stays in place whatever height its text ends up.
	/// </summary>
	private void Place(TipCorner corner)
	{
		if (corner == TipCorner.Center)
		{
			AnchorLeft = AnchorRight = AnchorTop = AnchorBottom = 0.5f;
			OffsetLeft = OffsetRight = OffsetTop = OffsetBottom = 0;
			GrowHorizontal = GrowVertical = GrowDirection.Both;
			return;
		}

		bool right = corner is TipCorner.TopRight or TipCorner.MiddleRight or TipCorner.BottomRight;
		float x = right ? 1 : 0;
		AnchorLeft = AnchorRight = x;
		OffsetLeft = OffsetRight = right ? -Margin : Margin;
		GrowHorizontal = right ? GrowDirection.Begin : GrowDirection.End;

		switch (corner)
		{
			case TipCorner.TopRight:
				AnchorTop = AnchorBottom = 0;
				OffsetTop = OffsetBottom = 80;
				GrowVertical = GrowDirection.End;
				break;
			case TipCorner.MiddleRight:
				AnchorTop = AnchorBottom = 0.5f;
				OffsetTop = OffsetBottom = 0;
				GrowVertical = GrowDirection.Both;
				break;
			default:
				AnchorTop = AnchorBottom = 1;
				OffsetTop = OffsetBottom = -Margin - 70;
				GrowVertical = GrowDirection.Begin;
				break;
		}
	}

	/// <summary>Collapses the tip to its title row (or expands it again).</summary>
	private void ToggleCollapsed()
	{
		_body.Visible = !_body.Visible;
		_hideButton.Text = _body.Visible ? "Hide" : "Show";
		// Re-pin to the corner so the panel shrinks back down (or grows) from there.
		Place(_corner);
	}

	private static Button SmallButton(string text, Color color)
	{
		var button = new Button { Text = text, Flat = true, MouseDefaultCursorShape = CursorShape.PointingHand };
		button.AddThemeFontSizeOverride("font_size", 13);
		button.AddThemeColorOverride("font_color", color);
		button.AddThemeColorOverride("font_hover_color", UiTheme.Text);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		return button;
	}
}
