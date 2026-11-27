using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// My Team: everything about the user's own team, reached from the hub. A tile for each screen (Roster, Game
/// Strategy, Trades and Free Agency). Screens opened from here
/// come back here. To add a screen, add a tile in <see cref="BuildTiles"/>.
/// </summary>
public partial class MyTeamScreen : BaseScreen
{
	private Team _team = null!;
	private Season _season = null!;
	private Button _rosterTile = null!;
	private Button _strategyTile = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"My Team  ·  {_team.FullName}";
		title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		GetNode<Button>("%BackButton").Pressed += () => ChangeScreen("MainHub");

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(UiTheme.CreateLabel(
			$"{_team.Overall} OVR  ·  {_season.RecordFor(_team).Display}  ·  {_team.Conference} Conference",
			18, UiTheme.MutedText, HorizontalAlignment.Center));

		// Two columns, so Coach Johnson's tour tip fits below the active tiles.
		var tiles = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		tiles.AddThemeConstantOverride("h_separation", 16);
		tiles.AddThemeConstantOverride("v_separation", 16);
		content.AddChild(tiles);
		BuildTiles(tiles);

		ShowTutorialTip();
	}

	private void BuildTiles(GridContainer tiles)
	{
		int injured = _team.Roster.Count(p => p.IsInjuredOn(UiTheme.GameDate));
		string payroll = _team.Payroll.ToString("0.0", CultureInfo.InvariantCulture);
		_rosterTile = MenuTile.Create(
			"Roster",
			"Every player's ratings, contract and stats. Click a name for the full card.",
			$"{_team.Roster.Count} players  ·  ${payroll}M payroll" + (injured > 0 ? $"  ·  {injured} injured" : ""),
			highlight: false,
			onPressed: () =>
			{
				RosterScreen.ReturnTo = "MyTeamScreen";
				ChangeScreen("RosterScreen");
			});
		tiles.AddChild(_rosterTile);

		// Flags a rotation that can't be played (an injured player still has minutes).
		var next = _season.UpcomingGameFor(_team);
		bool rotationProblem = next is not null && Lineup.InjuredWithMinutes(_team, next.Date).Count > 0;
		_strategyTile = MenuTile.Create(
			"Game Strategy",
			"Set your rotation's minutes and your offensive and defensive game plans.",
			// Offense, then defense (spelled out on hover): with the words "offense"/"defense" added, the longest
			// pair ("Run Through Star" + "Box-and-One") doesn't fit the tile.
			rotationProblem
				? "Rotation needs fixing!"
				: $"{_team.OffensiveStrategy.DisplayName()}  ·  {_team.DefensiveStrategy.DisplayName()}",
			highlight: rotationProblem,
			onPressed: () =>
			{
				GameStrategyScreen.ReturnTo = "MyTeamScreen";
				ChangeScreen("GameStrategyScreen");
			});
		_strategyTile.TooltipText = $"Offense: {_team.OffensiveStrategy.DisplayName()}\nDefense: {_team.DefensiveStrategy.DisplayName()}";
		tiles.AddChild(_strategyTile);

		// Trades: open until the deadline (highlighted in its last week).
		var league = GameSession.League!;
		int? daysLeft = TradeManager.DaysUntilDeadline(league);
		string deadline = TradeManager.TradeDeadline(_season).ToString("MMM d", CultureInfo.InvariantCulture);
		string tradeStatus = daysLeft switch
		{
			null when _season.Offseason is null && !_season.IsRegularSeasonComplete => $"Trade deadline passed ({deadline})",
			null => "Open during the regular season",
			0 => "Trade deadline is today!",
			1 => $"Trade deadline tomorrow ({deadline})",
			int days => $"Trade deadline: {deadline} ({days} days)",
		};
		tiles.AddChild(MenuTile.Create(
			"Trades",
			"Swap players and picks with other teams.",
			tradeStatus,
			highlight: daysLeft is <= 7,
			onPressed: daysLeft is not null ? () => ChangeScreen("TradeCenterScreen") : null));

		tiles.AddChild(FreeAgencyTile());
	}

	/// <summary>
	/// During the season: the in-season free-agent list. In the offseason, free agency is its own step, so the
	/// tile opens that step's screen while it's on, and is closed the rest of the offseason.
	/// </summary>
	private Button FreeAgencyTile()
	{
		const string title = "Free Agency";
		const string description = "Sign players who aren't on a team.";
		var league = GameSession.League!;

		if (RosterMoves.InSeasonSigningOpen(league))
		{
			int available = league.FreeAgents.Count;
			return MenuTile.Create(title, description,
				$"{available} available  ·  Roster {_team.Roster.Count} / {FreeAgencyManager.MaxRosterSize}",
				highlight: false, onPressed: () => ChangeScreen("InSeasonFreeAgencyScreen"));
		}

		var stage = _season.Offseason!.Stage;
		if (stage == OffseasonStage.FreeAgency)
			return MenuTile.Create(title, description, "Offseason free agency is open",
				highlight: true, onPressed: () => ChangeScreen("FreeAgencyScreen"));

		return MenuTile.Create(title, description,
			stage < OffseasonStage.FreeAgency ? "Opens at the offseason's Free Agency step" : "Reopens when the new season starts",
			highlight: false, onPressed: null);
	}

	/// <summary>Coach Johnson's tour passes through here: Roster first, then Game Strategy, then back to the hub.</summary>
	private void ShowTutorialTip()
	{
		// Back from the roster: on to Game Strategy.
		if (Tutorial.Step == TutorialStep.LeaveRoster)
			Tutorial.Advance(TutorialStep.OpenStrategy);

		const int width = 520;
		const int font = 17;
		var image = new Vector2(130, 160);
		switch (Tutorial.Step)
		{
			case TutorialStep.OpenRoster or TutorialStep.ViewPlayer:
				CoachTip.Show(this, TipCorner.BottomRight, width, Tutorial.Welcome, Tutorial.MyTeamRosterText,
						fontSize: font, imageSize: image)
					.Highlight(_rosterTile);
				break;
			case TutorialStep.OpenStrategy or TutorialStep.Rotation or TutorialStep.Strategies:
				CoachTip.Show(this, TipCorner.BottomRight, width, Tutorial.Confident, Tutorial.OpenStrategyText,
						fontSize: font, imageSize: image)
					.Highlight(_strategyTile);
				break;
			case TutorialStep.PlayFirstGame:
				// No tip: the user has been here before and knows the way back. The Back button just pulses.
				CoachTip.Pulse(GetNode<Button>("%BackButton"));
				break;
		}
	}
}
