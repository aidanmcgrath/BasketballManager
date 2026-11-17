using System.Linq;
using Godot;

public partial class GameStrategyScreen : BaseScreen
{
	private const int FontSize = 17;
	private const int RowPaddingHorizontal = 12;
	private const int RowPaddingVertical = 3;
	private const int CellSeparation = 10;

	// Fixed column widths (the Minutes slider takes whatever space is left).
	// Sized to fit the left ~65% of the screen.
	private const int NameWidth = 170;
	private const int PositionWidth = 50;
	private const int OverallWidth = 50;
	private const int SliderMinWidth = 200;
	private const int MinutesValueWidth = 70;

	/// <summary>The first five players in rotation order are the starting lineup.</summary>
	private const int StarterCount = 5;
	private const int StarterAccentWidth = 4;

	private static readonly Color MinutesOkColor = new(0.45f, 0.85f, 0.45f);

	private Team _team = null!;
	private Label _totalMinutesLabel = null!;
	private Button _backButton = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];

		SetUpHeader();
		BuildColumnHeaders();
		BuildPlayerRows();
		UpdateTotalMinutes();
	}

	private void SetUpHeader()
	{
		var textColor = _team.Colors.TextOnPrimary;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));

		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"{_team.FullName} Game Strategy";
		title.AddThemeColorOverride("font_color", textColor);

		GetNode<PanelContainer>("%TotalMinutesPanel").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 4, border: UiTheme.Border));
		_totalMinutesLabel = GetNode<Label>("%TotalMinutesLabel");

		// Placeholder panels for offensive/defensive strategy options.
		foreach (var panel in new[] { "%OffensePanel", "%DefensePanel" })
		{
			GetNode<PanelContainer>(panel).AddThemeStyleboxOverride("panel",
				UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 20, paddingVertical: 16, border: UiTheme.Border));
		}

		_backButton = GetNode<Button>("%BackButton");
		_backButton.Pressed += () =>
		{
			// The button is disabled while minutes are off, but double-check before leaving.
			if (IsMinutesValid())
				ChangeScreen("MainHub");
		};
	}

	private void BuildColumnHeaders()
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel", CreateRowStyle(new Color(0, 0, 0, 0)));
		header.AddChild(BuildCells(
			UiTheme.CreateLabel("Name", FontSize, UiTheme.MutedText),
			HeaderLabel("Pos"),
			HeaderLabel("OVR"),
			new Control(), // the slider column needs no heading; each row shows "N min"
			HeaderLabel("")));
		GetNode<VBoxContainer>("%ColumnHeaders").AddChild(header);
	}

	/// <summary>(Re)builds the rows in rotation order. Called on load and after a slider drag finishes.</summary>
	private void BuildPlayerRows()
	{
		var rows = GetNode<VBoxContainer>("%PlayerRows");
		foreach (var child in rows.GetChildren())
		{
			rows.RemoveChild(child);
			child.QueueFree();
		}

		var players = Lineup.OrderByRotation(_team.Roster);
		for (int i = 0; i < players.Count; i++)
		{
			bool isStarter = i < StarterCount;
			if (i == 0)
				rows.AddChild(CreateSectionLabel("Starting Lineup", UiTheme.Accent, topMargin: 0));
			else if (i == StarterCount)
				rows.AddChild(CreateSectionLabel("Bench", UiTheme.MutedText, topMargin: 14));

			// Alternate shading restarts in each section.
			int indexInSection = isStarter ? i : i - StarterCount;
			var background = indexInSection % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd;

			var style = CreateRowStyle(background);
			if (isStarter)
			{
				// Accent bar down the left edge marks the starting five.
				style.BorderColor = UiTheme.Accent;
				style.BorderWidthLeft = StarterAccentWidth;
			}

			var row = new PanelContainer();
			row.AddThemeStyleboxOverride("panel", style);
			row.AddChild(BuildPlayerCells(players[i]));
			rows.AddChild(row);
		}
	}

	private static Control CreateSectionLabel(string text, Color color, int topMargin)
	{
		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_top", topMargin);
		margin.AddThemeConstantOverride("margin_bottom", 2);
		margin.AddThemeConstantOverride("margin_left", 4);
		margin.AddChild(UiTheme.CreateLabel(text.ToUpperInvariant(), 15, color));
		return margin;
	}

	private HBoxContainer BuildPlayerCells(Player player)
	{
		var minutesLabel = CellLabel(FormatMinutes(player.AssignedMinutes));

		var slider = new HSlider
		{
			MinValue = 0,
			MaxValue = Player.MaxMinutesPerGame,
			Step = 1,
			Value = player.AssignedMinutes,
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		// No focus outline after clicking a slider (keyboard focus still works).
		slider.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

		slider.ValueChanged += value =>
		{
			player.AssignedMinutes = (int)value;
			minutesLabel.Text = FormatMinutes(player.AssignedMinutes);
			UpdateTotalMinutes();
		};

		// Re-sort once the user lets go, not while dragging (the row would jump out from under the mouse).
		slider.DragEnded += valueChanged =>
		{
			if (valueChanged)
				Callable.From(BuildPlayerRows).CallDeferred();
		};

		return BuildCells(
			UiTheme.CreateLabel(player.ShortName, FontSize),
			CellLabel(player.Position.Abbreviation()),
			CellLabel(player.Overall.ToString(), UiTheme.RatingColor(player.Overall)),
			slider,
			minutesLabel);
	}

	private int TotalAssignedMinutes() => _team.Roster.Sum(p => p.AssignedMinutes);

	private bool IsMinutesValid() => TotalAssignedMinutes() == Lineup.TeamMinutesPerGame;

	/// <summary>
	/// Shows total assigned minutes vs. the 240 available in a game (green when exact, orange otherwise)
	/// and only lets the user leave the page once the total is exactly 240.
	/// </summary>
	private void UpdateTotalMinutes()
	{
		int total = TotalAssignedMinutes();
		bool valid = total == Lineup.TeamMinutesPerGame;

		_totalMinutesLabel.Text = valid
			? $"Total: {total} / {Lineup.TeamMinutesPerGame} min"
			: $"Total: {total} / {Lineup.TeamMinutesPerGame} min  ·  must be exactly {Lineup.TeamMinutesPerGame} to leave";
		_totalMinutesLabel.AddThemeColorOverride("font_color", valid ? MinutesOkColor : UiTheme.Accent);

		_backButton.Disabled = !valid;
		_backButton.TooltipText = valid
			? ""
			: $"Assign exactly {Lineup.TeamMinutesPerGame} total minutes before leaving.";
	}

	/// <summary>Lays out one row's cells using the shared column widths, so headers and rows line up.</summary>
	private static HBoxContainer BuildCells(Label name, Label position, Label overall, Control minutes, Label minutesValue)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", CellSeparation);

		name.CustomMinimumSize = new Vector2(NameWidth, 0);
		row.AddChild(name);

		AddFixedCell(row, position, PositionWidth);
		AddFixedCell(row, overall, OverallWidth);

		minutes.CustomMinimumSize = new Vector2(SliderMinWidth, 0);
		minutes.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(minutes);

		AddFixedCell(row, minutesValue, MinutesValueWidth);
		return row;
	}

	private static void AddFixedCell(HBoxContainer row, Label label, int width)
	{
		label.CustomMinimumSize = new Vector2(width, 0);
		label.HorizontalAlignment = HorizontalAlignment.Center;
		row.AddChild(label);
	}

	private static string FormatMinutes(int minutes) => $"{minutes} min";

	private static Label HeaderLabel(string text) => UiTheme.CreateLabel(text, FontSize, UiTheme.MutedText);

	private static Label CellLabel(string text, Color? color = null) => UiTheme.CreateLabel(text, FontSize, color);

	private static StyleBoxFlat CreateRowStyle(Color background) =>
		UiTheme.CreateBox(background, cornerRadius: 4, paddingHorizontal: RowPaddingHorizontal, paddingVertical: RowPaddingVertical);
}
