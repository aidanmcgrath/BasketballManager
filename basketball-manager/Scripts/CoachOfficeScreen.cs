using System;
using Godot;

/// <summary>
/// The Coach's Office: everything about the user as a coach, reached from the hub. A tile for each
/// coach screen (Coaching Perks now; Coach Legacy and Career Stats are placeholders until they're built).
/// To add a screen, add a tile in <see cref="BuildTiles"/>.
/// </summary>
public partial class CoachOfficeScreen : BaseScreen
{
	private const int TileWidth = 360;
	private const int TileHeight = 170;

	private Coach _coach = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		var team = GameSession.SelectedTeam ??= league.Teams[0];
		_coach = GameSession.Coach ??= new Coach("Alex", "Smith");

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"{_coach.AddressedAs}'s Office";
		title.AddThemeColorOverride("font_color", team.Colors.TextOnPrimary);
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("MainHub");

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(UiTheme.CreateLabel(
			$"{_coach.FullName}  ·  Head Coach, {team.FullName}  ·  Level {_coach.Level}",
			18, UiTheme.MutedText, HorizontalAlignment.Center));
		int coachOfTheYear = _coach.AwardCount(AwardType.CoachOfTheYear);
		if (coachOfTheYear > 0)
		{
			content.AddChild(UiTheme.CreateLabel(
				coachOfTheYear == 1 ? "Coach of the Year" : $"{coachOfTheYear}x Coach of the Year",
				18, UiTheme.Accent, HorizontalAlignment.Center));
		}

		var tiles = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = FlowContainer.AlignmentMode.Center };
		tiles.AddThemeConstantOverride("h_separation", 16);
		tiles.AddThemeConstantOverride("v_separation", 16);
		content.AddChild(tiles);
		BuildTiles(tiles);
	}

	private void BuildTiles(HFlowContainer tiles)
	{
		int points = _coach.UnspentPoints;
		tiles.AddChild(CreateTile(
			"Coaching Perks",
			"Spend the points you earn by leveling up on perks that help your team.",
			points > 0 ? $"{points} perk point{(points == 1 ? "" : "s")} to spend!" : $"Level {_coach.Level}",
			highlight: points > 0,
			onPressed: () => ChangeScreen("CoachScreen")));

		tiles.AddChild(CreateTile(
			"Coach Legacy",
			"Your accomplishments and place in league history.",
			"Coming soon", highlight: false, onPressed: null));

		tiles.AddChild(CreateTile(
			"Career Stats",
			"Your record season by season, across your whole career.",
			"Coming soon", highlight: false, onPressed: null));
	}

	/// <summary>
	/// A large button with a title, a short description and a status line. Tiles without an action are
	/// shown disabled (for screens that aren't built yet). A highlighted tile gets an accent border.
	/// </summary>
	private static Button CreateTile(string title, string description, string status, bool highlight, Action? onPressed)
	{
		bool enabled = onPressed is not null;
		var button = new Button
		{
			CustomMinimumSize = new Vector2(TileWidth, TileHeight),
			Disabled = !enabled,
			MouseDefaultCursorShape = enabled ? CursorShape.PointingHand : CursorShape.Arrow,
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
		box.AddChild(UiTheme.CreateWrappedLabel(description, TileWidth - 40, 15, UiTheme.MutedText));
		box.AddChild(new Control { SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });
		box.AddChild(UiTheme.CreateLabel(status, 16, highlight ? UiTheme.Accent : UiTheme.MutedText));
		return button;
	}
}
