using System;
using System.Globalization;
using Godot;

/// <summary>Popup shown after a simulated game: final score, team stats and each team's stat leaders.</summary>
public static class GameResultPopup
{
	private const int PopupWidth = 660;
	private const int ValueColumnWidth = 230;
	private const int LabelColumnWidth = 140;
	private const int RowFontSize = 16;

	private static readonly Color WinColor = new(0.45f, 0.85f, 0.45f);
	private static readonly Color LossColor = new(0.95f, 0.4f, 0.4f);

	/// <summary>Opens the popup centered on screen. It removes itself when closed.</summary>
	/// <param name="parent">Any node in the current scene; the popup is attached to it.</param>
	/// <param name="game">A game that has been played.</param>
	/// <param name="userTeam">The user's team, used to word the result as a win or loss.</param>
	public static PopupPanel Show(Node parent, Game game, Team userTeam)
	{
		if (game.HomeStats is null || game.AwayStats is null)
			throw new ArgumentException("The game has not been played yet.", nameof(game));

		var popup = new PopupPanel();
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 14, border: UiTheme.Border));

		// Spacing is kept tight so the whole popup fits in the 720px-tall window.
		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 6);
		popup.AddChild(content);

		// --- Header: FINAL (/OT), date, result for the user ---
		string final = game.OvertimePeriods switch
		{
			0 => "FINAL",
			1 => "FINAL / OT",
			_ => $"FINAL / {game.OvertimePeriods}OT",
		};
		content.AddChild(UiTheme.CreateLabel(final, 16, UiTheme.Accent, HorizontalAlignment.Center));
		content.AddChild(UiTheme.CreateLabel(
			game.Date.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture),
			15, UiTheme.MutedText, HorizontalAlignment.Center));

		// --- Scoreboard: away on the left, home on the right ---
		content.AddChild(BuildScoreboard(game));

		bool userWon = game.Winner == userTeam;
		var opponent = game.OpponentOf(userTeam);
		content.AddChild(UiTheme.CreateLabel(
			userWon ? $"{userTeam.Name} beat the {opponent.Name}" : $"{userTeam.Name} lose to the {opponent.Name}",
			18, userWon ? WinColor : LossColor, HorizontalAlignment.Center));

		var away = game.AwayStats;
		var home = game.HomeStats;

		// --- Team stats ---
		content.AddChild(new HSeparator());
		var teamStats = CreateComparisonGrid(away.Team.Abbreviation, "Team Stats", home.Team.Abbreviation);
		AddComparisonRow(teamStats, "Field Goals", Shooting(away.FieldGoalsMade, away.FieldGoalsAttempted), Shooting(home.FieldGoalsMade, home.FieldGoalsAttempted));
		AddComparisonRow(teamStats, "3-Pointers", Shooting(away.ThreePointersMade, away.ThreePointersAttempted), Shooting(home.ThreePointersMade, home.ThreePointersAttempted));
		AddComparisonRow(teamStats, "Free Throws", Shooting(away.FreeThrowsMade, away.FreeThrowsAttempted), Shooting(home.FreeThrowsMade, home.FreeThrowsAttempted));
		AddComparisonRow(teamStats, "Rebounds", away.Rebounds.ToString(), home.Rebounds.ToString());
		AddComparisonRow(teamStats, "Assists", away.Assists.ToString(), home.Assists.ToString());
		AddComparisonRow(teamStats, "Turnovers", away.Turnovers.ToString(), home.Turnovers.ToString());
		AddComparisonRow(teamStats, "Steals", away.Steals.ToString(), home.Steals.ToString());
		AddComparisonRow(teamStats, "Blocks", away.Blocks.ToString(), home.Blocks.ToString());
		content.AddChild(teamStats);

		// --- Leaders ---
		content.AddChild(new HSeparator());
		var leaders = CreateComparisonGrid("", "Leaders", "");
		AddComparisonRow(leaders, "Points", LeaderText(away, s => s.Points), LeaderText(home, s => s.Points));
		AddComparisonRow(leaders, "Rebounds", LeaderText(away, s => s.Rebounds), LeaderText(home, s => s.Rebounds));
		AddComparisonRow(leaders, "Assists", LeaderText(away, s => s.Assists), LeaderText(home, s => s.Assists));
		content.AddChild(leaders);

		// --- Injuries (only if someone got hurt) ---
		if (game.Injuries.Count > 0)
		{
			content.AddChild(new HSeparator());
			content.AddChild(UiTheme.CreateLabel("Injuries", RowFontSize, UiTheme.Accent, HorizontalAlignment.Center));
			foreach (var injury in game.Injuries)
			{
				var team = game.HomeTeam.Roster.Contains(injury.Player) ? game.HomeTeam : game.AwayTeam;
				content.AddChild(UiTheme.CreateLabel(
					$"{team.Abbreviation}  {injury.Player.ShortName} — {injury.Type.Name}, out {injury.TimeRemainingText(game.Date)}",
					RowFontSize, UiTheme.Injury, HorizontalAlignment.Center));
			}
		}

		var continueButton = new Button
		{
			Text = "Continue",
			CustomMinimumSize = new Vector2(180, 44),
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
		};
		continueButton.AddThemeFontSizeOverride("font_size", 18);
		continueButton.Pressed += popup.Hide;
		content.AddChild(continueButton);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		popup.PopupCentered();
		return popup;
	}

	/// <summary>[Away team] [score]  -  [score] [Home team]. The winner's score is bright, the loser's dimmed.</summary>
	private static Control BuildScoreboard(Game game)
	{
		bool homeWon = game.Winner == game.HomeTeam;

		var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		row.AddThemeConstantOverride("separation", 18);

		row.AddChild(CreateTeamBlock(game.AwayTeam, "Away"));
		row.AddChild(CreateScoreLabel(game.AwayScore!.Value, won: !homeWon));
		row.AddChild(UiTheme.CreateLabel("–", 36, UiTheme.MutedText, HorizontalAlignment.Center));
		row.AddChild(CreateScoreLabel(game.HomeScore!.Value, won: homeWon));
		row.AddChild(CreateTeamBlock(game.HomeTeam, "Home"));
		return row;
	}

	private static Label CreateScoreLabel(int score, bool won)
	{
		var label = UiTheme.CreateLabel(score.ToString(), 48, won ? UiTheme.Text : UiTheme.MutedText, HorizontalAlignment.Center);
		label.CustomMinimumSize = new Vector2(80, 0);
		return label;
	}

	private static Control CreateTeamBlock(Team team, string venue)
	{
		var textColor = team.Colors.TextOnPrimary;

		var block = new PanelContainer { CustomMinimumSize = new Vector2(170, 0) };
		block.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(
			team.Colors.Primary, cornerRadius: 8, paddingHorizontal: 12, paddingVertical: 8, border: UiTheme.Border));

		var text = new VBoxContainer();
		text.AddThemeConstantOverride("separation", 0);
		text.AddChild(UiTheme.CreateLabel(team.City, 14, textColor with { A = 0.85f }, HorizontalAlignment.Center));
		text.AddChild(UiTheme.CreateLabel(team.Name, 22, textColor, HorizontalAlignment.Center));
		text.AddChild(UiTheme.CreateLabel(venue, 12, textColor with { A = 0.7f }, HorizontalAlignment.Center));
		block.AddChild(text);
		return block;
	}

	/// <summary>A three-column grid: away value | stat name | home value, with a heading row.</summary>
	private static GridContainer CreateComparisonGrid(string awayHeading, string title, string homeHeading)
	{
		var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
		grid.AddThemeConstantOverride("h_separation", 12);
		grid.AddThemeConstantOverride("v_separation", 3);

		grid.AddChild(Cell(awayHeading, ValueColumnWidth, UiTheme.MutedText));
		grid.AddChild(Cell(title, LabelColumnWidth, UiTheme.Accent));
		grid.AddChild(Cell(homeHeading, ValueColumnWidth, UiTheme.MutedText));
		return grid;
	}

	private static void AddComparisonRow(GridContainer grid, string label, string awayValue, string homeValue)
	{
		grid.AddChild(Cell(awayValue, ValueColumnWidth, UiTheme.Text));
		grid.AddChild(Cell(label, LabelColumnWidth, UiTheme.MutedText));
		grid.AddChild(Cell(homeValue, ValueColumnWidth, UiTheme.Text));
	}

	private static Label Cell(string text, int width, Color color)
	{
		var label = UiTheme.CreateLabel(text, RowFontSize, color, HorizontalAlignment.Center);
		label.CustomMinimumSize = new Vector2(width, 0);
		return label;
	}

	/// <summary>e.g. "41-88 (46.6%)".</summary>
	private static string Shooting(int made, int attempted)
	{
		string pct = attempted == 0 ? "0.0" : (100.0 * made / attempted).ToString("0.0", CultureInfo.InvariantCulture);
		return $"{made}-{attempted} ({pct}%)";
	}

	/// <summary>e.g. "J. Smith  28".</summary>
	private static string LeaderText(TeamGameStats stats, Func<PlayerGameStats, int> stat)
	{
		var leader = stats.Leader(stat);
		return leader is null ? "—" : $"{leader.Player.ShortName}  {stat(leader)}";
	}
}
