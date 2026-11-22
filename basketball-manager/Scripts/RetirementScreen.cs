using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// Offseason step after the awards: every player retiring across the league, with their age, overall and
/// career stats. The user's own retirees get their own section at the top. Every column heading sorts both sections.
/// </summary>
public partial class RetirementScreen : BaseScreen
{
	private const int FontSize = 16;
	private const int RowPaddingHorizontal = 12;
	private const int RowPaddingVertical = 4;

	/// <summary>Columns after the name: heading and width.</summary>
	private static readonly (string Header, int Width)[] Columns =
	{
		("Team", 70),
		("Pos", 50),
		("Age", 50),
		("OVR", 50),
		("Seasons", 75),
		("GP", 60),
		("PPG", 60),
		("RPG", 60),
		("APG", 60),
	};

	private const int NameMinWidth = 260;

	private Team _team = null!;
	private Offseason _offseason = null!;
	private PanelContainer _header = null!;
	private VBoxContainer _list = null!;

	// Every column sorts both sections; best overall first to begin with.
	private static readonly ListSort Sort = new("OVR");

	public override void _Ready()
	{
		// Normally reached from the hub once the offseason starts. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		var season = league.Season;
		if (season.Offseason is null)
		{
			if (!season.IsRegularSeasonComplete)
				GameSession.SimulateThrough(season.Games[^1].Date);
			GameSession.EnsurePlayoffsStarted();
			GameSession.SimulateRestOfPlayoffs();
			GameSession.StartOffseason();
		}
		var offseason = season.Offseason!;

		var content = GetNode<VBoxContainer>("%Content");
		content.AddChild(BuildHeader($"{season.StartYear + 1} Retirements", offseason.Retirements.Count));
		_offseason = offseason;
		_header = new PanelContainer();
		_header.AddThemeStyleboxOverride("panel", RowStyle(new Color(0, 0, 0, 0)));
		content.AddChild(_header);

		var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		content.AddChild(scroll);
		_list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		_list.AddThemeConstantOverride("separation", 2);
		scroll.AddChild(_list);
		BuildList();

		// Continue finishes this step of the offseason (or just goes back if it's already done).
		var footer = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		content.AddChild(footer);
		bool current = offseason.Stage == OffseasonStage.Retirements;
		var continueButton = new Button { Text = current ? "Continue" : "Back to Hub", CustomMinimumSize = new Vector2(220, 48) };
		continueButton.AddThemeFontSizeOverride("font_size", 19);
		continueButton.Pressed += () =>
		{
			if (current)
			{
				GameSession.FinishOffseasonStage();
				GameSession.AutoSave();
			}
			ChangeScreen("MainHub");
		};
		footer.AddChild(continueButton);
	}

	private Control BuildHeader(string title, int count)
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 16, paddingVertical: 8));
		var row = new HBoxContainer();
		header.AddChild(row);

		var titleLabel = UiTheme.CreateLabel(title, 28, _team.Colors.TextOnPrimary);
		titleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(titleLabel);
		row.AddChild(UiTheme.CreateLabel(count == 1 ? "1 player retiring" : $"{count} players retiring",
			18, _team.Colors.TextOnPrimary with { A = 0.85f }));
		return header;
	}

	private static Control SectionLabel(string text, Color color, int topMargin)
	{
		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_top", topMargin);
		margin.AddThemeConstantOverride("margin_bottom", 2);
		margin.AddThemeConstantOverride("margin_left", 4);
		margin.AddChild(UiTheme.CreateLabel(text.ToUpperInvariant(), 15, color));
		return margin;
	}

	/// <summary>The headings and both sections (your retirees, then the rest of the league), in the current sort order.</summary>
	private void BuildList()
	{
		foreach (var node in new Node[] { _header, _list })
		{
			foreach (var child in node.GetChildren())
			{
				node.RemoveChild(child);
				child.QueueFree();
			}
		}
		_header.AddChild(Cells(Sort.Header("Player", FontSize, BuildList, HorizontalAlignment.Left),
			Columns.Select(c => (Control)Sort.Header(c.Header, FontSize, BuildList)).ToArray()));

		var yours = Sort.Apply(_offseason.Retirements.Where(r => r.Team == _team), SortKey, r => r.Overall).ToList();
		var others = Sort.Apply(_offseason.Retirements.Where(r => r.Team != _team), SortKey, r => r.Overall).ToList();

		_list.AddChild(SectionLabel($"Your Team ({_team.Name})", UiTheme.Accent, topMargin: 0));
		if (yours.Count == 0)
			_list.AddChild(UiTheme.CreateLabel("None of your players are retiring.", FontSize, UiTheme.MutedText));
		for (int i = 0; i < yours.Count; i++)
			_list.AddChild(PlayerRow(yours[i], i));

		_list.AddChild(SectionLabel("Around the League", UiTheme.MutedText, topMargin: 14));
		if (others.Count == 0)
			_list.AddChild(UiTheme.CreateLabel("No other players are retiring.", FontSize, UiTheme.MutedText));
		for (int i = 0; i < others.Count; i++)
			_list.AddChild(PlayerRow(others[i], i));
	}

	private static System.IComparable? SortKey(Retirement r, string column)
	{
		var career = r.Career;
		double? PerGame(double value) => career.GamesPlayed == 0 ? null : value;
		return column switch
		{
			"Player" => $"{r.Player.LastName} {r.Player.FirstName}",
			"Team" => r.Team.Abbreviation,
			"Pos" => (int)r.Player.Position,
			"Age" => r.Age,
			"Seasons" => career.Seasons,
			"GP" => career.GamesPlayed,
			"PPG" => PerGame(career.PointsPerGame),
			"RPG" => PerGame(career.ReboundsPerGame),
			"APG" => PerGame(career.AssistsPerGame),
			_ => r.Overall,
		};
	}

	private Control PlayerRow(Retirement retirement, int index)
	{
		var player = retirement.Player;
		var career = retirement.Career;

		// Name, plus a note when an injury pushed them into retirement.
		var nameCell = new HBoxContainer();
		nameCell.AddThemeConstantOverride("separation", 10);
		nameCell.AddChild(UiTheme.CreateLabel(player.FullName, FontSize));
		if (retirement.InjuryReason is { } injury)
			nameCell.AddChild(UiTheme.CreateLabel($"after {injury}", 13, UiTheme.Injury));
		if (career.AwardsText is { Length: > 0 } awards)
			nameCell.AddChild(UiTheme.CreateLabel(awards, 13, UiTheme.Accent));

		var teamCell = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		teamCell.AddThemeConstantOverride("separation", 6);
		var swatch = new PanelContainer { CustomMinimumSize = new Vector2(5, 16), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		swatch.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(retirement.Team.Colors.Primary, cornerRadius: 2));
		teamCell.AddChild(swatch);
		teamCell.AddChild(UiTheme.CreateLabel(retirement.Team.Abbreviation, FontSize));

		string PerGame(double value) => career.GamesPlayed == 0 ? "—" : value.ToString("0.0", CultureInfo.InvariantCulture);

		var row = new PanelContainer();
		row.AddThemeStyleboxOverride("panel", RowStyle(index % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd));
		row.AddChild(Cells(nameCell,
			teamCell,
			Cell(player.Position.Abbreviation()),
			Cell(retirement.Age.ToString()),
			Cell(retirement.Overall.ToString(), UiTheme.RatingColor(retirement.Overall)),
			Cell(career.Seasons.ToString()),
			Cell(career.GamesPlayed.ToString()),
			Cell(PerGame(career.PointsPerGame)),
			Cell(PerGame(career.ReboundsPerGame)),
			Cell(PerGame(career.AssistsPerGame))));
		return row;
	}

	/// <summary>Name cell (takes the spare width), then the fixed-width columns.</summary>
	private static HBoxContainer Cells(Control name, params Control[] cells)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);
		name.CustomMinimumSize = new Vector2(NameMinWidth, 0);
		name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(name);
		for (int i = 0; i < cells.Length; i++)
		{
			cells[i].CustomMinimumSize = new Vector2(Columns[i].Width, 0);
			if (cells[i] is Label label)
				label.HorizontalAlignment = HorizontalAlignment.Center;
			row.AddChild(cells[i]);
		}
		return row;
	}

	private static Label Cell(string text, Color? color = null) => UiTheme.CreateLabel(text, FontSize, color);

	private static StyleBoxFlat RowStyle(Color background) =>
		UiTheme.CreateBox(background, cornerRadius: 4, paddingHorizontal: RowPaddingHorizontal, paddingVertical: RowPaddingVertical);
}
