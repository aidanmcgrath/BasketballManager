using System.Globalization;
using Godot;

/// <summary>Western and Eastern Conference standings side by side: rank, team, record, win % and games behind.</summary>
public partial class StandingsScreen : BaseScreen
{
	private const int FontSize = 16;

	// Column widths (Team takes whatever is left).
	private const int RankWidth = 30;
	private const int RecordWidth = 70;
	private const int PctWidth = 60;
	private const int BehindWidth = 50;

	/// <summary>Screen the Back button returns to. Set before opening; resets to the hub afterwards.</summary>
	public static string ReturnTo { get; set; } = "MainHub";

	private Team _team = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		var season = league.Season;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"{season.DisplayName} Standings";
		title.AddThemeColorOverride("font_color", _team.Colors.TextOnPrimary);
		GetNode<Button>("%BackButton").Pressed += () =>
		{
			string target = ReturnTo;
			ReturnTo = "MainHub";
			ChangeScreen(target);
		};

		var conferences = GetNode<HBoxContainer>("%Conferences");
		conferences.AddChild(BuildConference(season, Conference.Western));
		conferences.AddChild(BuildConference(season, Conference.Eastern));
	}

	/// <summary>One conference's table in a card. The user's team is highlighted.</summary>
	private Control BuildConference(Season season, Conference conference)
	{
		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		card.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 12, border: UiTheme.Border));

		var table = new VBoxContainer();
		table.AddThemeConstantOverride("separation", 2);
		card.AddChild(table);

		table.AddChild(UiTheme.CreateLabel($"{conference} Conference", 20, UiTheme.Accent));
		table.AddChild(BuildRow(new Color(0, 0, 0, 0), null,
			Cell("", RankWidth, UiTheme.MutedText),
			Cell("", 0, UiTheme.MutedText, HorizontalAlignment.Left),
			Cell("W-L", RecordWidth, UiTheme.MutedText),
			Cell("PCT", PctWidth, UiTheme.MutedText),
			Cell("GB", BehindWidth, UiTheme.MutedText)));

		var standings = season.Standings(conference);
		for (int i = 0; i < standings.Count; i++)
		{
			var record = standings[i];
			bool isUser = record.Team == _team;
			var background = isUser ? UiTheme.Accent with { A = 0.18f } : i % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd;
			var textColor = isUser ? UiTheme.Accent : UiTheme.Text;

			double behind = record.GamesBehind(standings[0]);
			string gamesBehind = behind <= 0 ? "—" : behind.ToString("0.#", CultureInfo.InvariantCulture);
			// ".625" style, the usual way win percentage is shown in standings.
			string pct = record.WinPct.ToString(".000", CultureInfo.InvariantCulture);
			if (record.WinPct >= 1)
				pct = "1.000";

			table.AddChild(BuildRow(background, isUser ? UiTheme.Accent : null,
				Cell((i + 1).ToString(), RankWidth, UiTheme.MutedText),
				TeamCell(record.Team, textColor),
				Cell(record.Display, RecordWidth, textColor),
				Cell(pct, PctWidth, textColor),
				Cell(gamesBehind, BehindWidth, UiTheme.MutedText)));

			// Seeds 1-6 make the playoffs outright; 7-10 go to the play-in tournament.
			if (i + 1 == PlayoffSpots && standings.Count > PlayoffSpots)
				table.AddChild(CutLine("Playoffs", PlayoffColor));
			else if (i + 1 == PlayInSpots && standings.Count > PlayInSpots)
				table.AddChild(CutLine("Play-In", UiTheme.Accent));
		}

		return card;
	}

	/// <summary>Teams ranked this high or better clinch a playoff spot.</summary>
	private const int PlayoffSpots = 6;

	/// <summary>Teams ranked below the playoff spots, down to this rank, make the play-in tournament.</summary>
	private const int PlayInSpots = 10;

	private static readonly Color PlayoffColor = new(0.45f, 0.85f, 0.45f);

	/// <summary>A thin colored line across the table with a small label, marking a cutoff.</summary>
	private static Control CutLine(string label, Color color)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);

		var line = new ColorRect
		{
			Color = color with { A = 0.7f },
			CustomMinimumSize = new Vector2(0, 2),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		row.AddChild(line);
		row.AddChild(UiTheme.CreateLabel(label.ToUpperInvariant(), 11, color));
		return row;
	}

	/// <summary>A small swatch in the team's color, then the full team name.</summary>
	private static Control TeamCell(Team team, Color textColor)
	{
		var cell = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		cell.AddThemeConstantOverride("separation", 10);

		var swatch = new PanelContainer
		{
			CustomMinimumSize = new Vector2(6, 18),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		swatch.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 2));
		cell.AddChild(swatch);

		cell.AddChild(UiTheme.CreateLabel(team.FullName, FontSize, textColor));
		return cell;
	}

	private static PanelContainer BuildRow(Color background, Color? accentEdge, params Control[] cells)
	{
		var style = UiTheme.CreateBox(background, cornerRadius: 4, paddingHorizontal: 10, paddingVertical: 3);
		if (accentEdge is { } edge)
		{
			style.BorderColor = edge;
			style.BorderWidthLeft = 4;
		}

		var row = new PanelContainer();
		row.AddThemeStyleboxOverride("panel", style);

		var cellsBox = new HBoxContainer();
		cellsBox.AddThemeConstantOverride("separation", 8);
		foreach (var cell in cells)
			cellsBox.AddChild(cell);
		row.AddChild(cellsBox);
		return row;
	}

	/// <param name="width">Fixed width, or 0 to take the remaining space.</param>
	private static Label Cell(string text, int width, Color color, HorizontalAlignment alignment = HorizontalAlignment.Center)
	{
		var label = UiTheme.CreateLabel(text, FontSize, color, alignment);
		if (width > 0)
			label.CustomMinimumSize = new Vector2(width, 0);
		else
			label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		return label;
	}
}
