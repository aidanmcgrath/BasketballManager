using System;
using Godot;

/// <summary>Shared colors and small widget helpers so screens look consistent.</summary>
public static class UiTheme
{
	public static readonly Color Background = new(0.08f, 0.09f, 0.12f);
	public static readonly Color PopupBackground = new(0.11f, 0.12f, 0.16f);
	public static readonly Color Accent = new(1f, 0.55f, 0.1f);
	public static readonly Color Text = new(0.95f, 0.95f, 0.97f);
	public static readonly Color MutedText = new(0.62f, 0.65f, 0.72f);
	public static readonly Color RowEven = new(0.13f, 0.14f, 0.18f);
	public static readonly Color RowOdd = new(0.10f, 0.11f, 0.15f);
	public static readonly Color Border = new(1f, 1f, 1f, 0.12f);
	public static readonly Color Injury = new(0.85f, 0.25f, 0.25f);

	/// <summary>
	/// Today's date in the game world (falls back to the real date if no game is loaded,
	/// e.g. when running a scene on its own).
	/// </summary>
	public static DateOnly GameDate =>
		GameSession.League?.Season.CurrentDate ?? DateOnly.FromDateTime(DateTime.Today);

	/// <summary>A small red "OUT · 3 wks" tag. Hovering shows the injury and expected return date.</summary>
	public static Control CreateInjuryTag(Injury injury, DateOnly today)
	{
		var tag = new PanelContainer
		{
			SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
			MouseFilter = Control.MouseFilterEnum.Stop,
			TooltipText = $"{injury.Type.Name} — expected back {injury.ReturnDate.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}",
		};
		tag.AddThemeStyleboxOverride("panel", CreateBox(Injury, cornerRadius: 3, paddingHorizontal: 6, paddingVertical: 1));

		var label = CreateLabel($"OUT · {injury.TimeRemainingText(today)}", 12, Colors.White);
		label.MouseFilter = Control.MouseFilterEnum.Pass;
		tag.AddChild(label);
		return tag;
	}

	/// <summary>
	/// Sets <paramref name="scroll"/> to <paramref name="value"/> once its (rebuilt) contents have been laid out.
	/// Setting it straight away doesn't stick: until the new rows are sized, there's nothing to scroll.
	/// </summary>
	public static void RestoreScroll(ScrollContainer? scroll, int value)
	{
		if (scroll is null || value <= 0 || !scroll.IsInsideTree())
			return;
		// Layout finishes by the end of this frame, so the next frame's process step is late enough.
		scroll.GetTree().Connect(SceneTree.SignalName.ProcessFrame, Callable.From(() =>
		{
			if (GodotObject.IsInstanceValid(scroll))
				scroll.ScrollVertical = value;
		}), (uint)GodotObject.ConnectFlags.OneShot);
	}

	/// <summary>
	/// Call before rebuilding a list's rows (e.g. after clicking one to select it): keeps the list scrolled
	/// where it was instead of jumping back to the top.
	/// </summary>
	public static void PreserveScroll(ScrollContainer? scroll)
	{
		if (scroll is not null)
			RestoreScroll(scroll, scroll.ScrollVertical);
	}

	/// <summary>A muted "(R)" after a rookie's name. Hovering explains it.</summary>
	public static Label CreateRookieTag(int fontSize = 15)
	{
		var label = CreateLabel("(R)", fontSize, MutedText);
		label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		label.MouseFilter = Control.MouseFilterEnum.Stop;
		label.TooltipText = "Rookie: first NBA season";
		return label;
	}

	/// <summary>
	/// Opens a popup centered on screen and sized to its contents. After the first layout pass (when wrapped
	/// text knows its real width and height), it shrinks to fit and re-centers, so it's never taller than needed.
	/// </summary>
	public static void ShowFitted(PopupPanel popup)
	{
		popup.PopupCentered();
		Callable.From(() =>
		{
			if (!GodotObject.IsInstanceValid(popup) || !popup.Visible)
				return;
			popup.ResetSize();
			popup.MoveToCenter();
		}).CallDeferred();
	}

	/// <summary>A word-wrapping label with a fixed width, so it measures its height correctly inside popups.</summary>
	public static Label CreateWrappedLabel(string text, int width, int fontSize = 16, Color? color = null,
		HorizontalAlignment alignment = HorizontalAlignment.Left)
	{
		var label = CreateLabel(text, fontSize, color, alignment);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.CustomMinimumSize = new Vector2(width, 0);
		return label;
	}

	/// <summary>Color for a 0-99 rating: gold for elite, green for good, fading to red for poor.</summary>
	public static Color RatingColor(int rating) => rating switch
	{
		>= 90 => new Color(1f, 0.8f, 0.25f),
		>= 80 => new Color(0.45f, 0.85f, 0.45f),
		>= 70 => Text,
		>= 60 => new Color(0.95f, 0.7f, 0.35f),
		_ => new Color(0.95f, 0.4f, 0.4f),
	};

	public static Label CreateLabel(
		string text,
		int fontSize = 16,
		Color? color = null,
		HorizontalAlignment alignment = HorizontalAlignment.Left)
	{
		var label = new Label
		{
			Text = text,
			HorizontalAlignment = alignment,
			VerticalAlignment = VerticalAlignment.Center,
		};
		label.AddThemeFontSizeOverride("font_size", fontSize);
		label.AddThemeColorOverride("font_color", color ?? Text);
		return label;
	}

	public static StyleBoxFlat CreateBox(
		Color background,
		int cornerRadius = 0,
		int paddingHorizontal = 0,
		int paddingVertical = 0,
		Color? border = null)
	{
		var style = new StyleBoxFlat { BgColor = background };
		style.SetCornerRadiusAll(cornerRadius);
		style.ContentMarginLeft = style.ContentMarginRight = paddingHorizontal;
		style.ContentMarginTop = style.ContentMarginBottom = paddingVertical;
		if (border is { } borderColor)
		{
			style.BorderColor = borderColor;
			style.SetBorderWidthAll(1);
		}
		return style;
	}
}
