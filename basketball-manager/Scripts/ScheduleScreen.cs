using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

public partial class ScheduleScreen : BaseScreen
{
	private const int FontSize = 17;
	private const int RowPaddingHorizontal = 14;
	private const int RowPaddingVertical = 5;

	// Fixed column widths (the Opponent column takes whatever space is left).
	private const int GameNumberWidth = 60;
	private const int DateWidth = 170;
	private const int OpponentMinWidth = 320;
	private const int LocationWidth = 110;
	private const int ResultWidth = 140;

	private const float SwatchSize = 14f;

	/// <summary>Screen the Back button returns to. Set before opening; resets to the hub afterwards.</summary>
	public static string ReturnTo { get; set; } = "MainHub";

	private Team _team = null!;
	private Season _season = null!;
	private List<Game> _teamGames = null!;
	private Game? _nextGame;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;
		_teamGames = _season.GamesFor(_team).ToList();
		_nextGame = _season.NextGameFor(_team);

		SetUpHeader();
		BuildColumnHeaders();
		BuildMonthTabs();
	}

	private void SetUpHeader()
	{
		var textColor = _team.Colors.TextOnPrimary;

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(_team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 8));

		var title = GetNode<Label>("%TitleLabel");
		title.Text = $"{_team.FullName} Schedule";
		title.AddThemeColorOverride("font_color", textColor);

		var subtitle = GetNode<Label>("%SubtitleLabel");
		subtitle.Text = $"{_season.DisplayName} Regular Season";
		subtitle.AddThemeColorOverride("font_color", textColor);

		GetNode<Button>("%BackButton").Pressed += () =>
		{
			string target = ReturnTo;
			ReturnTo = "MainHub";
			ChangeScreen(target);
		};
	}

	/// <summary>One toggle button per month of the season. Opens on the month of the next game.</summary>
	private void BuildMonthTabs()
	{
		var tabs = GetNode<HBoxContainer>("%MonthTabs");
		var group = new ButtonGroup();

		var months = _teamGames
			.Select(g => (g.Date.Year, g.Date.Month))
			.Distinct()
			.ToList();

		var startMonth = _nextGame is { } next ? (next.Date.Year, next.Date.Month) : months[^1];

		foreach (var (year, month) in months)
		{
			string monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month);
			var button = new Button
			{
				Text = monthName,
				ToggleMode = true,
				ButtonGroup = group,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				CustomMinimumSize = new Vector2(0, 40),
			};
			button.AddThemeFontSizeOverride("font_size", 18);
			button.AddThemeColorOverride("font_pressed_color", UiTheme.Accent);
			button.AddThemeColorOverride("font_hover_pressed_color", UiTheme.Accent);
			button.Pressed += () => ShowMonth(year, month);
			tabs.AddChild(button);

			if ((year, month) == startMonth)
				button.ButtonPressed = true;
		}

		ShowMonth(startMonth.Item1, startMonth.Item2);
	}

	private void BuildColumnHeaders()
	{
		var header = new PanelContainer();
		header.AddThemeStyleboxOverride("panel", CreateRowStyle(new Color(0, 0, 0, 0)));
		header.AddChild(BuildCells(
			HeaderLabel("#"),
			HeaderLabel("Date"),
			UiTheme.CreateLabel("Opponent", FontSize, UiTheme.MutedText),
			HeaderLabel("Location"),
			HeaderLabel("Result")));
		GetNode<VBoxContainer>("%ColumnHeaders").AddChild(header);
	}

	private void ShowMonth(int year, int month)
	{
		var rows = GetNode<VBoxContainer>("%GameRows");
		foreach (var child in rows.GetChildren())
		{
			rows.RemoveChild(child);
			child.QueueFree();
		}

		var monthGames = _teamGames
			.Select((game, index) => (Game: game, Number: index + 1))
			.Where(x => x.Game.Date.Year == year && x.Game.Date.Month == month)
			.ToList();

		for (int i = 0; i < monthGames.Count; i++)
		{
			var (game, number) = monthGames[i];
			bool isNext = game == _nextGame;
			var background = i % 2 == 0 ? UiTheme.RowEven : UiTheme.RowOdd;

			var row = new PanelContainer();
			row.AddThemeStyleboxOverride("panel", CreateRowStyle(background, highlight: isNext));
			row.AddChild(BuildCells(
				CellLabel(number.ToString()),
				CellLabel(game.Date.ToString("ddd, MMM d", CultureInfo.InvariantCulture)),
				CreateOpponentCell(game),
				CellLabel(game.IsHome(_team) ? "Home" : "Away"),
				CreateResultLabel(game, isNext)));
			rows.AddChild(row);
		}

		GetNode<ScrollContainer>("%ScrollContainer").ScrollVertical = 0;
	}

	/// <summary>A small swatch in the opponent's color, then "vs Team" (home) or "@ Team" (away).</summary>
	private Control CreateOpponentCell(Game game)
	{
		var opponent = game.OpponentOf(_team);

		var cell = new HBoxContainer();
		cell.AddThemeConstantOverride("separation", 10);

		var swatch = new PanelContainer
		{
			CustomMinimumSize = new Vector2(SwatchSize, SwatchSize),
			SizeFlagsVertical = SizeFlags.ShrinkCenter,
		};
		swatch.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(opponent.Colors.Primary, cornerRadius: 3, border: UiTheme.Border));
		cell.AddChild(swatch);

		string prefix = game.IsHome(_team) ? "vs" : "@";
		cell.AddChild(CellLabel($"{prefix} {opponent.FullName}"));
		return cell;
	}

	private Label CreateResultLabel(Game game, bool isNext)
	{
		if (game.IsPlayed)
		{
			int us = game.ScoreFor(_team)!.Value;
			int them = game.ScoreFor(game.OpponentOf(_team))!.Value;
			bool won = us > them;
			return CellLabel(
				$"{(won ? "W" : "L")} {us}-{them}",
				won ? new Color(0.45f, 0.85f, 0.45f) : new Color(0.95f, 0.4f, 0.4f));
		}

		return isNext ? CellLabel("Next", UiTheme.Accent) : CellLabel("—", UiTheme.MutedText);
	}

	/// <summary>Lays out one row's cells using the shared column widths, so headers and rows line up.</summary>
	private static HBoxContainer BuildCells(Label number, Label date, Control opponent, Label location, Label result)
	{
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 8);

		AddFixedCell(row, number, GameNumberWidth);
		AddFixedCell(row, date, DateWidth);

		opponent.CustomMinimumSize = new Vector2(OpponentMinWidth, 0);
		opponent.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(opponent);

		AddFixedCell(row, location, LocationWidth);
		AddFixedCell(row, result, ResultWidth);
		return row;
	}

	private static void AddFixedCell(HBoxContainer row, Label label, int width)
	{
		label.CustomMinimumSize = new Vector2(width, 0);
		label.HorizontalAlignment = HorizontalAlignment.Center;
		row.AddChild(label);
	}

	private static Label HeaderLabel(string text) => UiTheme.CreateLabel(text, FontSize, UiTheme.MutedText);

	private static Label CellLabel(string text, Color? color = null) => UiTheme.CreateLabel(text, FontSize, color);

	private static StyleBoxFlat CreateRowStyle(Color background, bool highlight = false)
	{
		var style = UiTheme.CreateBox(background, cornerRadius: 4,
			paddingHorizontal: RowPaddingHorizontal, paddingVertical: RowPaddingVertical);
		if (highlight)
		{
			style.BorderColor = UiTheme.Accent;
			style.SetBorderWidthAll(2);
		}
		return style;
	}
}
