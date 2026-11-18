using System;
using System.Globalization;
using Godot;

/// <summary>Popup shown after a simulated game: final score, team stats, the Player of the Game, and any injuries.</summary>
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
		AddShootingRow(teamStats, "Field Goals", away.FieldGoalsMade, away.FieldGoalsAttempted, home.FieldGoalsMade, home.FieldGoalsAttempted);
		AddShootingRow(teamStats, "3-Pointers", away.ThreePointersMade, away.ThreePointersAttempted, home.ThreePointersMade, home.ThreePointersAttempted);
		AddShootingRow(teamStats, "Free Throws", away.FreeThrowsMade, away.FreeThrowsAttempted, home.FreeThrowsMade, home.FreeThrowsAttempted);
		AddCountRow(teamStats, "Rebounds", away.Rebounds, home.Rebounds);
		AddCountRow(teamStats, "Assists", away.Assists, home.Assists);
		AddCountRow(teamStats, "Turnovers", away.Turnovers, home.Turnovers, higherIsBetter: false);
		AddCountRow(teamStats, "Steals", away.Steals, home.Steals);
		AddCountRow(teamStats, "Blocks", away.Blocks, home.Blocks);
		content.AddChild(teamStats);

		// --- Player of the Game ---
		if (game.PlayerOfTheGame is { } star)
		{
			content.AddChild(new HSeparator());
			content.AddChild(UiTheme.CreateLabel("Player of the Game", RowFontSize, UiTheme.Accent, HorizontalAlignment.Center));
			content.AddChild(BuildPlayerOfTheGame(star, game.TeamOf(star)));
		}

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
		name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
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

		// Name and team.
		var heading = new HBoxContainer();
		heading.AddThemeConstantOverride("separation", 12);
		body.AddChild(heading);

		var nameBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		nameBox.AddThemeConstantOverride("separation", -2);
		nameBox.AddChild(UiTheme.CreateLabel(player.FullName, 22));
		nameBox.AddChild(UiTheme.CreateLabel($"{player.Position.DisplayName()}  ·  {team.FullName}", 14, UiTheme.MutedText));
		heading.AddChild(nameBox);

		var teamTag = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
		teamTag.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 4, paddingHorizontal: 12, paddingVertical: 4, border: UiTheme.Border));
		teamTag.AddChild(UiTheme.CreateLabel(team.Abbreviation, 18, team.Colors.TextOnPrimary, HorizontalAlignment.Center));
		heading.AddChild(teamTag);

		// Counting stats.
		var statRow = new HBoxContainer();
		body.AddChild(statRow);
		foreach (var (label, value) in new[]
		{
			("PTS", line.Points), ("REB", line.Rebounds), ("AST", line.Assists),
			("STL", line.Steals), ("BLK", line.Blocks), ("TOV", line.Turnovers), ("MIN", line.Minutes),
		})
		{
			var cell = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
			cell.AddThemeConstantOverride("separation", -4);
			cell.AddChild(UiTheme.CreateLabel(value.ToString(), 22, label == "PTS" ? UiTheme.Accent : UiTheme.Text, HorizontalAlignment.Center));
			cell.AddChild(UiTheme.CreateLabel(label, 12, UiTheme.MutedText, HorizontalAlignment.Center));
			statRow.AddChild(cell);
		}

		// Shooting splits.
		body.AddChild(UiTheme.CreateLabel(
			$"FG {line.FieldGoalsMade}-{line.FieldGoalsAttempted}   ·   3PT {line.ThreePointersMade}-{line.ThreePointersAttempted}   ·   FT {line.FreeThrowsMade}-{line.FreeThrowsAttempted}",
			15, UiTheme.MutedText, HorizontalAlignment.Center));

		return card;
	}
}
