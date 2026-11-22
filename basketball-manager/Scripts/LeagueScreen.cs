using System.Linq;
using Godot;

/// <summary>
/// League: the rest of the NBA, reached from the hub. Tiles for the Schedule, the Standings and the Awards Race.
/// Screens opened from here come back here. To add a screen, add a tile in <see cref="BuildTiles"/>.
/// </summary>
public partial class LeagueScreen : BaseScreen
{
	private League _league = null!;
	private Team _team = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		_league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= _league.Teams[0];

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"League  ·  {_league.Season.DisplayName}";
		title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("MainHub");

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(UiTheme.CreateLabel(_league.Season.PhaseName, 18, UiTheme.MutedText, HorizontalAlignment.Center));
		var tiles = MenuTile.CreateGrid();
		content.AddChild(tiles);
		BuildTiles(tiles);
	}

	private void BuildTiles(HFlowContainer tiles)
	{
		var season = _league.Season;

		// Schedule: the user's next game.
		string schedule = season.UpcomingGameFor(_team) is { } next
			? $"Next: {(next.IsHome(_team) ? "vs" : "@")} {next.OpponentOf(_team).Name}  ·  {next.Date.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture)}"
			: "No games left this season";
		tiles.AddChild(MenuTile.Create(
			"Schedule",
			"Every game on your calendar, with results and box scores.",
			schedule, highlight: false,
			onPressed: () =>
			{
				ScheduleScreen.ReturnTo = "LeagueScreen";
				ChangeScreen("ScheduleScreen");
			}));

		// Standings: where the user's team sits.
		var standings = season.Standings(_team.Conference);
		int rank = standings.FindIndex(r => r.Team == _team) + 1;
		string conference = _team.Conference == Conference.Eastern ? "East" : "West";
		tiles.AddChild(MenuTile.Create(
			"Standings",
			"Both conferences: records, win percentage and games behind.",
			$"{_team.Name}: {AwardCalculator.Ordinal(rank)} in the {conference}  ·  {season.RecordFor(_team).Display}",
			highlight: false,
			onPressed: () =>
			{
				StandingsScreen.ReturnTo = "LeagueScreen";
				ChangeScreen("StandingsScreen");
			}));

		tiles.AddChild(MenuTile.Create(
			"Awards Race",
			"Who's leading the way for MVP, DPOY, Rookie of the Year, Sixth Man and Coach of the Year.",
			"", highlight: false,
			onPressed: () => ChangeScreen("AwardsRaceScreen")));
	}
}
