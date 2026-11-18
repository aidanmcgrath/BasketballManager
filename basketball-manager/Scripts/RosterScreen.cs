using System.Globalization;
using System.Linq;
using Godot;

public partial class RosterScreen : BaseScreen
{
	private const int FontSize = 17;
	private const int RowPaddingHorizontal = 14;
	private const int RowPaddingVertical = 4;

	/// <summary>Fixed width for player names plus an injury tag; fits the longest generated names.</summary>
	private const int NameWidth = 300;

	/// <summary>
	/// Columns after Name, in order. Each has a minimum width, and they share any extra
	/// space evenly so the table fills the screen.
	/// </summary>
	private static readonly (string Header, int MinWidth)[] Columns =
	{
		("Pos", 60),
		("OVR", 60),
		("Age", 60),
		("PPG", 70),
		("APG", 70),
		("RPG", 70),
		("Salary", 110),
		("Contract", 100),
	};

	/// <summary>Shown in stat columns for players who haven't played yet this season.</summary>
	private const string NoStat = "—";

	private Team _team = null!;
	private Season _season = null!;

	public override void _Ready()
	{
		// Normally a team has been picked already. Falling back to the first team lets
		// this scene be run on its own with F6 for testing.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;

		SetUpHeader();
		BuildColumnHeaders();
		BuildPlayerRows();
	}

	private void SetUpHeader()
	{
		var primary = _team.Colors.Primary;
		var textColor = _team.Colors.TextOnPrimary;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));

		var teamName = GetNode<Label>("%TeamNameLabel");
		teamName.Text = $"{_team.FullName} Roster";
		teamName.AddThemeColorOverride("font_color", textColor);

		var payroll = GetNode<Label>("%PayrollLabel");
		payroll.Text = $"Payroll: ${_team.Payroll.ToString("0.0", CultureInfo.InvariantCulture)}M";
		payroll.AddThemeColorOverride("font_color", textColor);

		var backButton = GetNode<Button>("%BackButton");
		backButton.Pressed += () => ChangeScreen("MainHub");
	}

	private void BuildColumnHeaders()
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel", CreateRowStyle(new Color(0, 0, 0, 0)));
		header.AddChild(BuildCells(
			UiTheme.CreateLabel("Name", FontSize, UiTheme.MutedText),
			Columns.Select(c => UiTheme.CreateLabel(c.Header, FontSize, UiTheme.MutedText)).ToArray()));
		GetNode<VBoxContainer>("%ColumnHeaders").AddChild(header);
	}

	private void BuildPlayerRows()
	{
		var rows = GetNode<VBoxContainer>("%RosterRows");
		var players = _team.Roster.OrderByDescending(p => p.Overall).ThenBy(p => p.Position).ToList();
		var today = UiTheme.GameDate;

		for (int i = 0; i < players.Count; i++)
		{
			var player = players[i];

			// Wrapping the link keeps its clickable area to the text, not the whole column.
			var nameCell = new HBoxContainer();
			nameCell.AddThemeConstantOverride("separation", 8);
			nameCell.AddChild(CreateNameLink(player));
			if (player.IsInjuredOn(today))
				nameCell.AddChild(UiTheme.CreateInjuryTag(player.Injury!, today));

			var stats = _season.StatsFor(player);

			var row = new PanelContainer();
			row.AddThemeStyleboxOverride("panel", CreateRowStyle(i % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd));
			row.AddChild(BuildCells(nameCell,
				CellLabel(player.Position.Abbreviation()),
				CellLabel(player.Overall.ToString(), UiTheme.RatingColor(player.Overall)),
				CellLabel(player.Age.ToString()),
				StatLabel(stats, s => s.PointsPerGame),
				StatLabel(stats, s => s.AssistsPerGame),
				StatLabel(stats, s => s.ReboundsPerGame),
				CellLabel(player.SalaryDisplay),
				CellLabel(player.ContractDisplay)));
			rows.AddChild(row);
		}
	}

	private LinkButton CreateNameLink(Player player)
	{
		var link = new LinkButton
		{
			Text = player.FullName,
			Underline = LinkButton.UnderlineMode.OnHover,
			FocusMode = FocusModeEnum.All,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		link.AddThemeFontSizeOverride("font_size", FontSize);
		link.AddThemeColorOverride("font_color", UiTheme.Text);
		link.AddThemeColorOverride("font_hover_color", UiTheme.Accent);
		link.AddThemeColorOverride("font_focus_color", UiTheme.Accent);
		link.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
		link.Pressed += () => PlayerStatsPopup.Show(this, player, _team);
		return link;
	}

	/// <summary>
	/// Lays out one row: a fixed-width name cell, then one cell per entry in <see cref="Columns"/>.
	/// Headers and player rows both go through here so the columns line up.
	/// </summary>
	private static HBoxContainer BuildCells(Control name, params Label[] cells)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);

		name.CustomMinimumSize = new Vector2(NameWidth, 0);
		row.AddChild(name);

		for (int i = 0; i < cells.Length; i++)
		{
			var cell = cells[i];
			cell.CustomMinimumSize = new Vector2(Columns[i].MinWidth, 0);
			cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			cell.HorizontalAlignment = HorizontalAlignment.Center;
			row.AddChild(cell);
		}
		return row;
	}

	private static Label CellLabel(string text, Color? color = null) => UiTheme.CreateLabel(text, FontSize, color);

	/// <summary>A per-game average to one decimal (e.g. "18.4"), or a dash if the player hasn't played yet.</summary>
	private static Label StatLabel(PlayerSeasonStats? stats, System.Func<PlayerSeasonStats, double> perGame) =>
		stats is null || stats.GamesPlayed == 0
			? CellLabel(NoStat, UiTheme.MutedText)
			: CellLabel(perGame(stats).ToString("0.0", CultureInfo.InvariantCulture));

	private static StyleBoxFlat CreateRowStyle(Color background) =>
		UiTheme.CreateBox(background, cornerRadius: 4, paddingHorizontal: RowPaddingHorizontal, paddingVertical: RowPaddingVertical);
}
