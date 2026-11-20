using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Game summary shown after the user's game is simulated: final score, team stats,
/// the Player of the Game, and injuries (new ones in this game, plus the user's players who are healthy again).
/// </summary>
public partial class GameResultScreen : BaseScreen
{
	/// <summary>The game to show. Set before changing to this screen.</summary>
	public static Game? Game { get; set; }

	/// <summary>The user team's injury changes from that game. Set before changing to this screen.</summary>
	public static InjuryReport? Injuries { get; set; }

	private const int ValueColumnWidth = 160;
	private const int LabelColumnWidth = 140;
	private const int RowFontSize = 17;

	private static readonly Color WinColor = new(0.45f, 0.85f, 0.45f);
	private static readonly Color LossColor = new(0.95f, 0.4f, 0.4f);

	private Team _team = null!;

	public override void _Ready()
	{
		// Normally a game was just played. The fallback lets this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		if (Game is null || !Game.IsPlayed)
		{
			Game = GameSession.SimulateNextGame(out var injuries);
			Injuries = injuries;
		}
		if (Game is null)
		{
			ChangeScreen("MainHub");
			return;
		}

		Build(Game, Injuries ?? new InjuryReport());

		// The first game of Coach Johnson's tour: he wraps up.
		if (Tutorial.Step is TutorialStep.PlayFirstGame or TutorialStep.WrapUp)
		{
			Tutorial.Advance(TutorialStep.WrapUp);
			CoachTip.Show(this, TipCorner.BottomLeft, 480, Tutorial.Confident, Tutorial.WrapUpText,
				"Got It", () => { Tutorial.Finish(); CoachTip.Clear(this); });
		}
	}

	private void Build(Game game, InjuryReport injuries)
	{
		var content = GetNode<VBoxContainer>("%Content");
		var away = game.AwayStats!;
		var home = game.HomeStats!;

		// --- Header: FINAL (/OT) and date, in the user's team colors ---
		string final = game.OvertimePeriods switch
		{
			0 => "FINAL",
			1 => "FINAL / OT",
			_ => $"FINAL / {game.OvertimePeriods}OT",
		};
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		// Postseason games also say which round and game, e.g. "Conference Finals · Game 3".
		var playoffs = GameSession.League?.Season.Playoffs;
		string round = playoffs?.Describe(game) is { } description ? $"  ·  {description}" : "";
		header.AddChild(UiTheme.CreateLabel(
			$"{final}{round}  ·  {game.Date.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture)}",
			24, _team.Colors.TextOnPrimary, HorizontalAlignment.Center));
		content.AddChild(header);

		// --- Scoreboard and result ---
		content.AddChild(BuildScoreboard(game));
		bool userWon = game.Winner == _team;
		var opponent = game.OpponentOf(_team);
		string result = userWon ? $"{_team.Name} beat the {opponent.Name}" : $"{_team.Name} lose to the {opponent.Name}";
		if (playoffs is not null && PostseasonNote(playoffs, game) is { } note)
			result += $"  ·  {note}";
		content.AddChild(UiTheme.CreateLabel(result, 20, userWon ? WinColor : LossColor, HorizontalAlignment.Center));

		// --- Body: team stats on the left; Player of the Game and injuries on the right ---
		var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 20);
		content.AddChild(body);

		var statsCard = CreateCard(body);
		statsCard.Alignment = BoxContainer.AlignmentMode.Center;
		var teamStats = CreateComparisonGrid(away.Team.Abbreviation, "Team Stats", home.Team.Abbreviation);
		AddShootingRow(teamStats, "Field Goals", away.FieldGoalsMade, away.FieldGoalsAttempted, home.FieldGoalsMade, home.FieldGoalsAttempted);
		AddShootingRow(teamStats, "3-Pointers", away.ThreePointersMade, away.ThreePointersAttempted, home.ThreePointersMade, home.ThreePointersAttempted);
		AddShootingRow(teamStats, "Free Throws", away.FreeThrowsMade, away.FreeThrowsAttempted, home.FreeThrowsMade, home.FreeThrowsAttempted);
		AddCountRow(teamStats, "Rebounds", away.Rebounds, home.Rebounds);
		AddCountRow(teamStats, "Assists", away.Assists, home.Assists);
		AddCountRow(teamStats, "Turnovers", away.Turnovers, home.Turnovers, higherIsBetter: false);
		AddCountRow(teamStats, "Steals", away.Steals, home.Steals);
		AddCountRow(teamStats, "Blocks", away.Blocks, home.Blocks);
		statsCard.AddChild(teamStats);

		// The right card scrolls in case a game has lots of injuries.
		var sideCard = CreateCard(body);
		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		sideCard.AddChild(scroll);
		var side = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		side.AddThemeConstantOverride("separation", 8);
		scroll.AddChild(side);

		if (game.PlayerOfTheGame is { } star)
		{
			side.AddChild(UiTheme.CreateLabel("Player of the Game", 18, UiTheme.Accent, HorizontalAlignment.Center));
			side.AddChild(BuildPlayerOfTheGame(star, game.TeamOf(star)));
		}

		bool needsRotationFix = AddInjuries(side, game, injuries);
		bool leveledUp = AddCoachXp(side);

		// --- Footer ---
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		footer.AddThemeConstantOverride("separation", 14);
		content.AddChild(footer);

		if (leveledUp && GameSession.Coach is { } coach)
		{
			// Shown once the screen is up, so it opens on top of the result.
			Callable.From(() => LevelUpPopup.Show(this, coach, () =>
			{
				CoachScreen.ReturnTo = playoffs?.IsComplete == true ? "ChampionshipScreen" : "MainHub";
				Leave("CoachScreen");
			})).CallDeferred();
		}

		if (needsRotationFix)
		{
			var strategy = new Button { Text = "Game Strategy", CustomMinimumSize = new Vector2(200, 48) };
			strategy.AddThemeFontSizeOverride("font_size", 19);
			strategy.Pressed += () => Leave("GameStrategyScreen");
			footer.AddChild(strategy);
		}

		var continueButton = new Button { Text = "Continue", CustomMinimumSize = new Vector2(200, 48) };
		continueButton.AddThemeFontSizeOverride("font_size", 19);
		// After the last game of the Finals, Continue goes to the champion.
		continueButton.Pressed += () => Leave(playoffs?.IsComplete == true ? "ChampionshipScreen" : "MainHub");
		footer.AddChild(continueButton);
	}

	/// <summary>
	/// What a postseason result means: the series score ("Celtics lead series 3-1"), or for the play-in,
	/// e.g. "Celtics clinch the 7 seed" / "Celtics are eliminated" / "Celtics play again for the 8 seed".
	/// </summary>
	private string? PostseasonNote(Playoffs playoffs, Game game)
	{
		if (playoffs.SeriesOf(game) is { } series)
		{
			if (series.Round == PlayoffRound.Finals && series.Winner is { } champion)
				return $"{champion.Name} win the NBA Finals {series.WinsFor(champion)}-{series.WinsFor(series.Loser!)}!";
			return series.StatusText;
		}

		if (playoffs.PlayInGameOf(game) is not { } playIn || game.Winner is not { } winner)
			return null;
		var loser = game.OpponentOf(winner);
		return playIn.Type switch
		{
			PlayInGameType.SevenVsEight when loser == _team => $"{_team.Name} get one more chance for the 8 seed",
			PlayInGameType.SevenVsEight => $"{winner.Name} clinch the 7 seed",
			PlayInGameType.NineVsTen when loser == _team => $"{_team.Name} are eliminated",
			PlayInGameType.NineVsTen => $"{winner.Name} advance to the 8th seed game",
			_ when loser == _team => $"{_team.Name} are eliminated",
			_ => $"{winner.Name} clinch the 8 seed",
		};
	}

	private void Leave(string screen)
	{
		Game = null;
		Injuries = null;
		ChangeScreen(screen);
	}

	/// <summary>A raised panel filling half the body, holding a vertical stack.</summary>
	private static VBoxContainer CreateCard(HBoxContainer body)
	{
		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 20, paddingVertical: 14, border: UiTheme.Border));
		body.AddChild(card);
		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 8);
		card.AddChild(stack);
		return stack;
	}

	// ---------------------------------------------------------------------
	// Injuries
	// ---------------------------------------------------------------------

	/// <summary>
	/// Lists injuries from this game (both teams) and the user's players who are back from injury.
	/// </summary>
	/// <returns>True if the user needs to change their rotation (injured player with minutes, or a recovered player with none).</returns>
	private bool AddInjuries(VBoxContainer side, Game game, InjuryReport report)
	{
		bool mustFix = Lineup.InjuredWithMinutes(_team, report.NextGameDate).Count > 0;
		bool idleRecovered = report.Recovered.Any(p => p.AssignedMinutes == 0);

		if (game.Injuries.Count == 0 && report.Recovered.Count == 0)
		{
			side.AddChild(new HSeparator());
			side.AddChild(UiTheme.CreateLabel("No injuries this game", 15, UiTheme.MutedText, HorizontalAlignment.Center));
		}

		if (game.Injuries.Count > 0)
		{
			side.AddChild(new HSeparator());
			side.AddChild(UiTheme.CreateLabel("Injuries", 18, UiTheme.Injury, HorizontalAlignment.Center));
			foreach (var injury in game.Injuries)
			{
				var team = game.HomeTeam.Roster.Contains(injury.Player) ? game.HomeTeam : game.AwayTeam;
				side.AddChild(InjuryRow(
					$"{team.Abbreviation}  {injury.Player.ShortName}",
					$"{injury.Type.Name}  ·  out {injury.TimeRemainingText(game.Date)}",
					UiTheme.Injury));
			}
		}

		// Each hint goes under the section it's about.
		if (mustFix)
			side.AddChild(Hint("Injured players can't play. Set their minutes to 0 in Game Strategy (or use Auto-assign) before the next game.",
				UiTheme.Accent));

		if (report.Recovered.Count > 0)
		{
			side.AddChild(new HSeparator());
			side.AddChild(UiTheme.CreateLabel("Back From Injury", 18, WinColor, HorizontalAlignment.Center));
			foreach (var player in report.Recovered)
			{
				string from = player.Injury is { } old ? $"Recovered from {old.Type.Name}" : "Recovered";
				string minutes = player.AssignedMinutes > 0 ? $"{player.AssignedMinutes} min" : "0 min assigned";
				side.AddChild(InjuryRow($"{_team.Abbreviation}  {player.ShortName}", $"{from}  ·  {minutes}", WinColor));
			}
			if (idleRecovered)
				side.AddChild(Hint("Recovered players have no minutes yet. Add them back to the rotation in Game Strategy.",
					UiTheme.MutedText));
		}

		return mustFix || idleRecovered;
	}

	private static Label Hint(string text, Color color)
	{
		var hint = UiTheme.CreateLabel(text, 15, color);
		hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		return hint;
	}

	// ---------------------------------------------------------------------
	// Coach XP
	// ---------------------------------------------------------------------

	/// <summary>
	/// The XP the coach earned from this game (and any milestone it clinched), the progress bar toward
	/// the next level, and a level-up note.
	/// </summary>
	/// <returns>True if the coach leveled up.</returns>
	private static bool AddCoachXp(VBoxContainer side)
	{
		if (GameSession.Coach is not { } coach || GameSession.RecentXp.Count == 0)
			return false;

		side.AddChild(new HSeparator());
		int total = GameSession.RecentXp.Sum(a => a.Amount);
		side.AddChild(UiTheme.CreateLabel($"Coach XP  +{total.ToString("N0", CultureInfo.InvariantCulture)}", 18, UiTheme.Accent, HorizontalAlignment.Center));
		foreach (var award in GameSession.RecentXp)
			side.AddChild(InjuryRow($"+{award.Amount.ToString("N0", CultureInfo.InvariantCulture)} XP", award.Reason, UiTheme.Text));

		var (progress, needed) = coach.LevelProgress;
		side.AddChild(UiTheme.CreateLabel(
			$"Level {coach.Level}  ·  {progress.ToString("N0", CultureInfo.InvariantCulture)} / {needed.ToString("N0", CultureInfo.InvariantCulture)} XP to level {coach.Level + 1}",
			14, UiTheme.MutedText, HorizontalAlignment.Center));
		side.AddChild(CoachScreen.CreateXpBar(progress, needed));

		int levels = GameSession.RecentLevelsGained;
		if (levels > 0)
		{
			side.AddChild(UiTheme.CreateLabel(
				levels == 1 ? $"Level up! You reached level {coach.Level}." : $"Up {levels} levels! You reached level {coach.Level}.",
				17, WinColor, HorizontalAlignment.Center));
		}
		return levels > 0;
	}

	private static Control InjuryRow(string name, string details, Color detailColor)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 12);
		var nameLabel = UiTheme.CreateLabel(name, 16);
		nameLabel.CustomMinimumSize = new Vector2(160, 0);
		row.AddChild(nameLabel);
		var detailLabel = UiTheme.CreateLabel(details, 15, detailColor);
		detailLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		detailLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		row.AddChild(detailLabel);
		return row;
	}

	// ---------------------------------------------------------------------
	// Scoreboard
	// ---------------------------------------------------------------------

	/// <summary>[Away team] [score]  -  [score] [Home team]. The winner's score is bright, the loser's dimmed.</summary>
	private static Control BuildScoreboard(Game game)
	{
		bool homeWon = game.Winner == game.HomeTeam;

		var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		row.AddThemeConstantOverride("separation", 22);

		row.AddChild(CreateTeamBlock(game.AwayTeam, "Away"));
		row.AddChild(CreateScoreLabel(game.AwayScore!.Value, won: !homeWon));
		row.AddChild(UiTheme.CreateLabel("–", 40, UiTheme.MutedText, HorizontalAlignment.Center));
		row.AddChild(CreateScoreLabel(game.HomeScore!.Value, won: homeWon));
		row.AddChild(CreateTeamBlock(game.HomeTeam, "Home"));
		return row;
	}

	private static Label CreateScoreLabel(int score, bool won)
	{
		var label = UiTheme.CreateLabel(score.ToString(), 54, won ? UiTheme.Text : UiTheme.MutedText, HorizontalAlignment.Center);
		label.CustomMinimumSize = new Vector2(90, 0);
		return label;
	}

	private static Control CreateTeamBlock(Team team, string venue)
	{
		var textColor = team.Colors.TextOnPrimary;

		var block = new PanelContainer { CustomMinimumSize = new Vector2(220, 0) };
		block.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(
			team.Colors.Primary, cornerRadius: 8, paddingHorizontal: 12, paddingVertical: 8, border: UiTheme.Border));

		var text = new VBoxContainer();
		text.AddThemeConstantOverride("separation", 0);
		text.AddChild(UiTheme.CreateLabel(team.City, 15, textColor with { A = 0.85f }, HorizontalAlignment.Center));
		text.AddChild(UiTheme.CreateLabel(team.Name, 24, textColor, HorizontalAlignment.Center));
		text.AddChild(UiTheme.CreateLabel(venue, 12, textColor with { A = 0.7f }, HorizontalAlignment.Center));
		block.AddChild(text);
		return block;
	}

	// ---------------------------------------------------------------------
	// Team stats
	// ---------------------------------------------------------------------

	/// <summary>A three-column grid: away value | stat name | home value, with a heading row.</summary>
	private static GridContainer CreateComparisonGrid(string awayHeading, string title, string homeHeading)
	{
		var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		grid.AddThemeConstantOverride("h_separation", 12);
		grid.AddThemeConstantOverride("v_separation", 10);

		grid.AddChild(Cell(awayHeading, ValueColumnWidth, UiTheme.MutedText));
		grid.AddChild(Cell(title, LabelColumnWidth, UiTheme.Accent));
		grid.AddChild(Cell(homeHeading, ValueColumnWidth, UiTheme.MutedText));
		return grid;
	}

	/// <summary>A shooting row showing just the percentages (e.g. "46.6%"); the higher percentage is better.</summary>
	private static void AddShootingRow(GridContainer grid, string label, int awayMade, int awayAttempted, int homeMade, int homeAttempted)
	{
		double awayPct = Pct(awayMade, awayAttempted);
		double homePct = Pct(homeMade, homeAttempted);
		AddComparisonRow(grid, label, FormatPct(awayPct), FormatPct(homePct), awayPct, homePct, higherIsBetter: true);
	}

	private static void AddCountRow(GridContainer grid, string label, int away, int home, bool higherIsBetter = true) =>
		AddComparisonRow(grid, label, away.ToString(), home.ToString(), away, home, higherIsBetter);

	/// <summary>
	/// away value | stat name | home value. An arrow beside the stat name points toward the team that
	/// did better (◀ away, ▶ home, none on a tie), and the other team's value is dimmed.
	/// </summary>
	private static void AddComparisonRow(
		GridContainer grid, string label, string awayText, string homeText,
		double awayValue, double homeValue, bool higherIsBetter)
	{
		int better = awayValue.CompareTo(homeValue) * (higherIsBetter ? 1 : -1); // >0 away better, <0 home better
		bool awayBetter = better > 0;
		bool homeBetter = better < 0;

		grid.AddChild(Cell(awayText, ValueColumnWidth, homeBetter ? UiTheme.MutedText : UiTheme.Text));
		grid.AddChild(LabelWithArrow(label, awayBetter, homeBetter));
		grid.AddChild(Cell(homeText, ValueColumnWidth, awayBetter ? UiTheme.MutedText : UiTheme.Text));
	}

	/// <summary>The stat name centered, with an accent arrow on the side of the team that won the category.</summary>
	private static Control LabelWithArrow(string label, bool pointLeft, bool pointRight)
	{
		const int ArrowWidth = 18;

		var row = new HBoxContainer { CustomMinimumSize = new Vector2(LabelColumnWidth, 0) };
		row.AddThemeConstantOverride("separation", 0);

		var left = UiTheme.CreateLabel(pointLeft ? "◀" : "", RowFontSize - 2, UiTheme.Accent, HorizontalAlignment.Left);
		left.CustomMinimumSize = new Vector2(ArrowWidth, 0);
		row.AddChild(left);

		var name = UiTheme.CreateLabel(label, RowFontSize, UiTheme.MutedText, HorizontalAlignment.Center);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(name);

		var right = UiTheme.CreateLabel(pointRight ? "▶" : "", RowFontSize - 2, UiTheme.Accent, HorizontalAlignment.Right);
		right.CustomMinimumSize = new Vector2(ArrowWidth, 0);
		row.AddChild(right);

		return row;
	}

	private static Label Cell(string text, int width, Color color)
	{
		var label = UiTheme.CreateLabel(text, RowFontSize, color, HorizontalAlignment.Center);
		label.CustomMinimumSize = new Vector2(width, 0);
		return label;
	}

	/// <summary>Percentage rounded to one decimal, so ties are judged on what's actually displayed.</summary>
	private static double Pct(int made, int attempted) =>
		attempted == 0 ? 0 : System.Math.Round(100.0 * made / attempted, 1);

	/// <summary>e.g. "46.6%".</summary>
	private static string FormatPct(double pct) => $"{pct.ToString("0.0", CultureInfo.InvariantCulture)}%";

	// ---------------------------------------------------------------------
	// Player of the Game
	// ---------------------------------------------------------------------

	/// <summary>
	/// A card for the Player of the Game in their team's colors (colored edge + team tag):
	/// name, position and team, a row of counting stats, and their shooting splits.
	/// </summary>
	private static Control BuildPlayerOfTheGame(PlayerGameStats line, Team team)
	{
		var player = line.Player;

		var cardStyle = UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 10, border: UiTheme.Border);
		cardStyle.BorderColor = team.Colors.Primary;
		cardStyle.BorderWidthLeft = 6;
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", cardStyle);

		var body = new VBoxContainer();
		body.AddThemeConstantOverride("separation", 6);
		card.AddChild(body);

		var heading = new HBoxContainer();
		heading.AddThemeConstantOverride("separation", 12);
		body.AddChild(heading);

		var nameBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		nameBox.AddThemeConstantOverride("separation", -2);
		nameBox.AddChild(UiTheme.CreateLabel(player.FullName, 22));
		nameBox.AddChild(UiTheme.CreateLabel($"{player.Position.DisplayName()}  ·  {team.FullName}", 14, UiTheme.MutedText));
		heading.AddChild(nameBox);

		var teamTag = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		teamTag.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 4, paddingHorizontal: 12, paddingVertical: 4, border: UiTheme.Border));
		teamTag.AddChild(UiTheme.CreateLabel(team.Abbreviation, 18, team.Colors.TextOnPrimary, HorizontalAlignment.Center));
		heading.AddChild(teamTag);

		// The big three, large.
		body.AddChild(new HSeparator());
		body.AddChild(StatRow(30,
			("PTS", line.Points.ToString(), null, UiTheme.Accent),
			("REB", line.Rebounds.ToString(), null, UiTheme.Text),
			("AST", line.Assists.ToString(), null, UiTheme.Text)));

		// Shooting: made-attempted with the percentage underneath.
		body.AddChild(new HSeparator());
		body.AddChild(StatRow(20,
			("FG", $"{line.FieldGoalsMade}-{line.FieldGoalsAttempted}", ShotPct(line.FieldGoalsMade, line.FieldGoalsAttempted), UiTheme.Text),
			("3PT", $"{line.ThreePointersMade}-{line.ThreePointersAttempted}", ShotPct(line.ThreePointersMade, line.ThreePointersAttempted), UiTheme.Text),
			("FT", $"{line.FreeThrowsMade}-{line.FreeThrowsAttempted}", ShotPct(line.FreeThrowsMade, line.FreeThrowsAttempted), UiTheme.Text)));

		// Everything else.
		body.AddChild(new HSeparator());
		body.AddChild(StatRow(20,
			("STL", line.Steals.ToString(), null, UiTheme.Text),
			("BLK", line.Blocks.ToString(), null, UiTheme.Text),
			("TOV", line.Turnovers.ToString(), null, UiTheme.Text),
			("MIN", line.Minutes.ToString(), null, UiTheme.Text)));

		return card;
	}

	/// <summary>Evenly spaced stat tiles: value (with an optional detail line) above a small label.</summary>
	private static Control StatRow(int valueFontSize, params (string Label, string Value, string? Detail, Color Color)[] stats)
	{
		var row = new HBoxContainer();
		foreach (var (label, value, detail, color) in stats)
		{
			var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			cell.AddThemeConstantOverride("separation", -3);
			cell.AddChild(UiTheme.CreateLabel(value, valueFontSize, color, HorizontalAlignment.Center));
			if (detail is not null)
				cell.AddChild(UiTheme.CreateLabel(detail, 14, UiTheme.Text, HorizontalAlignment.Center));
			cell.AddChild(UiTheme.CreateLabel(label, 12, UiTheme.MutedText, HorizontalAlignment.Center));
			row.AddChild(cell);
		}
		return row;
	}

	/// <summary>e.g. "52.9%", or "–" with no attempts.</summary>
	private static string ShotPct(int made, int attempted) =>
		attempted == 0 ? "–" : FormatPct(Pct(made, attempted));
}
