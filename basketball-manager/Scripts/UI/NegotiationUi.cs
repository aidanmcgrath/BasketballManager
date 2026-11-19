using Godot;

/// <summary>Pieces shared by the contract negotiation screens (extensions and free agency).</summary>
public static class NegotiationUi
{
	public static readonly Color GoodColor = new(0.45f, 0.85f, 0.45f);

	/// <summary>The player's reaction to the last offer as a speech bubble, colored by how it went.</summary>
	public static Control ResponseBubble(Player player, string response, OfferReaction? reaction, NegotiationStatus status)
	{
		var color = status == NegotiationStatus.SignedElsewhere ? UiTheme.Injury : reaction switch
		{
			OfferReaction.Accepted => GoodColor,
			OfferReaction.Close or OfferReaction.Countered => UiTheme.Text,
			OfferReaction.Lowball => UiTheme.Accent,
			_ => UiTheme.Injury,
		};
		var style = UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 10, paddingHorizontal: 16, paddingVertical: 10, border: UiTheme.Border);
		style.BorderColor = color;
		style.BorderWidthLeft = 4;
		var bubble = new PanelContainer();
		bubble.AddThemeStyleboxOverride("panel", style);

		var text = new VBoxContainer();
		text.AddThemeConstantOverride("separation", 2);
		text.AddChild(UiTheme.CreateLabel(player.ShortName, 13, UiTheme.MutedText));
		var quote = UiTheme.CreateLabel($"\"{response}\"", 17, color);
		quote.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		text.AddChild(quote);
		bubble.AddChild(text);
		return bubble;
	}

	public static SpinBox CreateSpinBox(double min, double max, double step, double value, string prefix, string suffix)
	{
		var spin = new SpinBox
		{
			MinValue = min,
			MaxValue = max,
			Step = step,
			Value = value,
			Prefix = prefix,
			Suffix = suffix,
			Alignment = HorizontalAlignment.Center,
			CustomArrowStep = step,
		};
		spin.GetLineEdit().AddThemeFontSizeOverride("font_size", 20);
		return spin;
	}

	public static Control LabeledField(string label, Control field, int width)
	{
		var box = new VBoxContainer { CustomMinimumSize = new Vector2(width, 0) };
		box.AddThemeConstantOverride("separation", 4);
		box.AddChild(UiTheme.CreateLabel(label, 14, UiTheme.MutedText));
		box.AddChild(field);
		return box;
	}

	/// <summary>A player's name that opens his ratings card when clicked (like the roster screen).</summary>
	public static LinkButton PlayerLink(Node popupParent, Player player, Team? team, int fontSize, Color? color = null)
	{
		var link = new LinkButton
		{
			Text = player.FullName,
			Underline = LinkButton.UnderlineMode.OnHover,
			SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
			TooltipText = "View ratings",
		};
		link.AddThemeFontSizeOverride("font_size", fontSize);
		link.AddThemeColorOverride("font_color", color ?? UiTheme.Text);
		link.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
		link.AddThemeColorOverride("font_focus_color", color ?? UiTheme.Text);
		link.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
		link.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		link.Pressed += () => PlayerStatsPopup.Show(popupParent, player, team);
		return link;
	}
}
