using System;
using Godot;

/// <summary>
/// The large clickable tiles used on the hub's sub-menus (My Team, League, Coach's Office): a title, a short
/// description and a status line. Tiles without an action are shown disabled ("Coming soon").
/// </summary>
public static class MenuTile
{
	public const int Width = 360;
	public const int Height = 170;

	/// <param name="highlight">Gives the tile an accent border and accent status text (something needs attention).</param>
	/// <param name="onPressed">What the tile opens, or null for a screen that isn't built yet.</param>
	public static Button Create(string title, string description, string status, bool highlight, Action? onPressed)
	{
		bool enabled = onPressed is not null;
		var button = new Button
		{
			CustomMinimumSize = new Vector2(Width, Height),
			Disabled = !enabled,
			MouseDefaultCursorShape = enabled ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow,
		};
		var border = highlight ? UiTheme.Accent : UiTheme.Border;
		button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, border: border));
		button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.PopupBackground.Lightened(0.08f), cornerRadius: 8, border: UiTheme.Accent));
		button.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.PopupBackground.Lightened(0.12f), cornerRadius: 8, border: UiTheme.Accent));
		button.AddThemeStyleboxOverride("disabled", UiTheme.CreateBox(UiTheme.RowOdd, cornerRadius: 8, border: UiTheme.Border));
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		if (onPressed is not null)
			button.Pressed += onPressed;

		var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		margin.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		foreach (var side in new[] { "left", "right", "top", "bottom" })
			margin.AddThemeConstantOverride($"margin_{side}", 20);
		button.AddChild(margin);

		var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		box.AddThemeConstantOverride("separation", 8);
		margin.AddChild(box);

		box.AddChild(UiTheme.CreateLabel(title, 24, enabled ? UiTheme.Text : UiTheme.MutedText));
		box.AddChild(UiTheme.CreateWrappedLabel(description, Width - 40, 15, UiTheme.MutedText));
		box.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
		// Too long for one line? Cut short with "…" rather than spilling past the tile (full text on hover).
		var statusLabel = UiTheme.CreateLabel(status, 16, highlight ? UiTheme.Accent : UiTheme.MutedText);
		statusLabel.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		statusLabel.CustomMinimumSize = new Vector2(Width - 40, 0);
		box.AddChild(statusLabel);
		if (string.IsNullOrEmpty(button.TooltipText))
			button.TooltipText = status;
		return button;
	}

	/// <summary>A centered container that wraps tiles onto new rows as needed.</summary>
	public static HFlowContainer CreateGrid()
	{
		var grid = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = FlowContainer.AlignmentMode.Center };
		grid.AddThemeConstantOverride("h_separation", 16);
		grid.AddThemeConstantOverride("v_separation", 16);
		return grid;
	}
}
