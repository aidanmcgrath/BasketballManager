using Godot;

/// <summary>
/// The Coach's Office: everything about the user as a coach, reached from the hub. A tile for each
/// coach screen (Coaching Perks now; Coach Legacy and Career Stats are placeholders until they're built).
/// To add a screen, add a tile in <see cref="BuildTiles"/>.
/// </summary>
public partial class CoachOfficeScreen : BaseScreen
{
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

		var tiles = MenuTile.CreateGrid();
		content.AddChild(tiles);
		BuildTiles(tiles);
	}

	private void BuildTiles(HFlowContainer tiles)
	{
		int points = _coach.UnspentPoints;
		tiles.AddChild(MenuTile.Create(
			"Coaching Perks",
			"Spend the points you earn by leveling up on perks that help your team.",
			points > 0 ? $"{points} perk point{(points == 1 ? "" : "s")} to spend!" : $"Level {_coach.Level}",
			highlight: points > 0,
			onPressed: () => ChangeScreen("CoachScreen")));

		tiles.AddChild(MenuTile.Create(
			"Coach Legacy",
			"Your accomplishments and place in league history.",
			"Coming soon", highlight: false, onPressed: null));

		tiles.AddChild(MenuTile.Create(
			"Career Stats",
			"Your record season by season, across your whole career.",
			"Coming soon", highlight: false, onPressed: null));
	}
}
