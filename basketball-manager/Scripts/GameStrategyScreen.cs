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
	private const int NameWidth = 250; // name plus room for an injury tag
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
	private Label _injuryWarning = null!;
	private Button _backButton = null!;

	private Season _season = null!;

	/// <summary>Screen the Back button returns to (My Team when opened from there). Resets to the hub afterwards.</summary>
	public static string ReturnTo { get; set; } = "MainHub";

	private StrategyPanel<OffensiveStrategy>? _offensePanel;
	private StrategyPanel<DefensiveStrategy>? _defensePanel;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;

		SetUpHeader();
		BuildAutoAssignButton();
		BuildColumnHeaders();
		BuildPlayerRows();
		BuildStrategyPanels();
		UpdateTotalMinutes();

		if (Tutorial.Step == TutorialStep.OpenStrategy)
			Tutorial.Advance(TutorialStep.Rotation);
		ShowTutorialTip();
	}

	private Button _autoAssignButton = null!;

	/// <summary>
	/// Coach Johnson's tour: the rotation first (tip over the strategy side, Auto-assign pulsing), then the
	/// strategies (tip over the rotation side), then back to the hub for the first game.
	/// </summary>
	// Every tour tip on this screen is the same size (so they don't jump around between steps).
	private const int TipWidth = 620;
	private const int TipFont = 18;
	private static readonly Vector2 TipImage = new(150, 180);

	private void ShowTutorialTip()
	{
		switch (Tutorial.Step)
		{
			case TutorialStep.Rotation:
				// Two parts, both on the right (over the strategies): the rotation, then Auto-assign.
				CoachTip.Show(this, TipCorner.BottomRight, TipWidth, Tutorial.HandInPocket, Tutorial.RotationText,
					"Next", () =>
						CoachTip.Show(this, TipCorner.BottomRight, TipWidth, Tutorial.Confident, Tutorial.AutoAssignText,
								"Next", () => { Tutorial.Advance(TutorialStep.Strategies); ShowTutorialTip(); },
								fontSize: TipFont, imageSize: TipImage)
							.Highlight(_autoAssignButton),
					fontSize: TipFont, imageSize: TipImage);
				break;
			case TutorialStep.Strategies:
				// On the left (over the rotation), since he's talking about the strategies on the right.
				CoachTip.Show(this, TipCorner.BottomLeft, TipWidth, Tutorial.Welcome, Tutorial.StrategiesText,
						"Got It", () => { Tutorial.Advance(TutorialStep.PlayFirstGame); ShowTutorialTip(); },
						fontSize: TipFont, imageSize: TipImage)
					.Highlight(GetNode<Control>("%OffensePanel"))
					.Highlight(GetNode<Control>("%DefensePanel"));
				break;
			case TutorialStep.PlayFirstGame:
				CoachTip.Show(this, TipCorner.BottomLeft, TipWidth, Tutorial.Confident, Tutorial.StrategyDoneText,
						fontSize: TipFont, imageSize: TipImage)
					.Highlight(_backButton);
				break;
		}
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

		// Offensive/defensive strategy panels (padding kept tight so both fit in a 720px-tall window).
		foreach (var panel in new[] { "%OffensePanel", "%DefensePanel" })
		{
			GetNode<PanelContainer>(panel).AddThemeStyleboxOverride("panel",
				UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 18, paddingVertical: 12, border: UiTheme.Border));
		}

		_backButton = GetNode<Button>("%BackButton");
		_backButton.Pressed += () =>
		{
			// The button is disabled while minutes are off, but double-check before leaving.
			if (IsMinutesValid())
			{
				string target = ReturnTo;
				ReturnTo = "MainHub";
				ChangeScreen(target);
			}
		};
	}

	/// <summary>Date of the next game; injuries are judged against it (a player may heal before then).</summary>
	private System.DateOnly NextGameDate => _season.UpcomingGameFor(_team)?.Date ?? UiTheme.GameDate;

	/// <summary>Auto-assign button, placed next to the minutes total.</summary>
	private void BuildAutoAssignButton()
	{
		var button = new Button
		{
			Text = "Auto-assign",
			CustomMinimumSize = new Vector2(130, 0),
			TooltipText = "Give the best healthy players at each position the most minutes (32 / 16). Injured players get 0.",
		};
		button.AddThemeFontSizeOverride("font_size", 16);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		button.Pressed += () =>
		{
			Lineup.AssignDefaultMinutes(_team, NextGameDate);
			BuildPlayerRows();
			UpdateTotalMinutes();
		};

		_autoAssignButton = button;
		var totalPanel = GetNode<PanelContainer>("%TotalMinutesPanel");
		var header = totalPanel.GetParent();
		header.AddChild(button);
		header.MoveChild(button, totalPanel.GetIndex());
		((HBoxContainer)header).AddThemeConstantOverride("separation", 10);
	}

	private void BuildColumnHeaders()
	{
		_injuryWarning = UiTheme.CreateLabel("", 14, UiTheme.Injury);
		_injuryWarning.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		GetNode<VBoxContainer>("%ColumnHeaders").AddChild(_injuryWarning);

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

		var nameCell = new HBoxContainer();
		nameCell.AddThemeConstantOverride("separation", 8);
		nameCell.AddChild(UiTheme.CreateLabel(player.ShortName, FontSize));
		var gameDate = NextGameDate;
		if (player.IsInjuredOn(gameDate))
			nameCell.AddChild(UiTheme.CreateInjuryTag(player.Injury!, gameDate));

		return BuildCells(
			nameCell,
			CellLabel(player.Position.Abbreviation()),
			CellLabel(player.Overall.ToString(), UiTheme.RatingColor(player.Overall)),
			slider,
			minutesLabel);
	}

	// ---------------------------------------------------------------------
	// Offensive / defensive strategy
	// ---------------------------------------------------------------------

	private void BuildStrategyPanels()
	{
		_offensePanel = new StrategyPanel<OffensiveStrategy>(
			GetNode<VBoxContainer>("%OffenseContent"),
			s => s.DisplayName(), s => s.Description(),
			() => _team.OffensiveStrategy, s => _team.OffensiveStrategy = s,
			RefreshStrategyPanels);

		_defensePanel = new StrategyPanel<DefensiveStrategy>(
			GetNode<VBoxContainer>("%DefenseContent"),
			s => s.DisplayName(), s => s.Description(),
			() => _team.DefensiveStrategy, s => _team.DefensiveStrategy = s,
			RefreshStrategyPanels,
			DefensiveStrategies.RecommendationScore);

		RefreshStrategyPanels();
	}

	/// <summary>
	/// Recomputes every option's value for the current rotation and the next opponent:
	///   offense = roster fit, plus how it fares against the opponent's defense
	///   defense = roster fit, plus how it fares against the opponent's offense
	/// Called whenever a strategy or the minutes change.
	/// </summary>
	private void RefreshStrategyPanels()
	{
		if (_offensePanel is null || _defensePanel is null)
			return;

		var nextGame = _season.UpcomingGameFor(_team);
		var gameDate = nextGame?.Date ?? UiTheme.GameDate;
		var myMinutes = Lineup.GetGameMinutes(_team, gameDate);

		var offenseFit = System.Enum.GetValues<OffensiveStrategy>()
			.ToDictionary(s => s, s => OffensiveStrategies.FitPoints(s, myMinutes));
		var defenseFit = System.Enum.GetValues<DefensiveStrategy>()
			.ToDictionary(s => s, s => DefensiveStrategies.FitPoints(s, myMinutes));

		// The coach's Guru perks boost what each strategy is worth.
		var coach = _team.HeadCoach;
		System.Func<double, double> offenseBoost = p => CoachPerks.BoostOffense(coach, p);
		System.Func<double, double> defenseBoost = p => CoachPerks.BoostDefense(coach, p);

		if (nextGame is null)
		{
			_offensePanel.Refresh(offenseFit, null, "", offenseBoost);
			_defensePanel.Refresh(defenseFit, null, "", defenseBoost);
			return;
		}

		var opponent = nextGame.OpponentOf(_team);
		var offenseMatchup = offenseFit.Keys.ToDictionary(s => s,
			s => StrategyMatchup.OffensePoints(_team, s, opponent, gameDate));
		var defenseMatchup = defenseFit.Keys.ToDictionary(s => s,
			s => StrategyMatchup.DefensePoints(s, opponent, gameDate));

		_offensePanel.Refresh(offenseFit, offenseMatchup, $"vs {opponent.Abbreviation}'s {opponent.DefensiveStrategy.DisplayName()}", offenseBoost);
		_defensePanel.Refresh(defenseFit, defenseMatchup, $"vs {opponent.Abbreviation}'s {opponent.OffensiveStrategy.DisplayName()} offense", defenseBoost);
	}

	/// <summary>e.g. "Good (+0.8 pts/game)".</summary>
	private static string ValueText(double points)
	{
		string rating = points switch
		{
			>= 1.0 => "Great",
			>= 0.3 => "Good",
			> -0.3 => "Neutral",
			> StrategyMatchup.BadThreshold => "Poor",
			_ => "Bad",
		};
		string value = points.ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture);
		return $"{rating} ({value} pts/game)";
	}

	private static Color ValueColor(double points) => points switch
	{
		>= 0.3 => MinutesOkColor,
		> -0.3 => UiTheme.Text,
		> StrategyMatchup.BadThreshold => UiTheme.Accent,
		_ => UiTheme.Injury,
	};

	/// <summary>
	/// A strategy picker: six toggle buttons (2 x 3), then the selected option's description,
	/// roster fit, and matchup against the next opponent. A ★ marks the best roster fit.
	/// </summary>
	private sealed class StrategyPanel<T> where T : struct, System.Enum
	{
		private readonly System.Collections.Generic.Dictionary<T, Button> _buttons = new();
		private readonly System.Func<T, string> _name;
		private readonly System.Func<T, string> _description;
		private readonly System.Func<T> _getSelected;
		private readonly System.Func<T, double, double> _recommendationScore;
		private readonly Label _descriptionLabel;
		private readonly Label _fitLabel;
		private readonly Label _matchupLabel;

		public StrategyPanel(
			VBoxContainer content,
			System.Func<T, string> name,
			System.Func<T, string> description,
			System.Func<T> getSelected,
			System.Action<T> setSelected,
			System.Action onChanged,
			System.Func<T, double, double>? recommendationScore = null)
		{
			_recommendationScore = recommendationScore ?? ((_, fit) => fit);
			_name = name;
			_description = description;
			_getSelected = getSelected;

			var grid = new GridContainer { Columns = 2 };
			grid.AddThemeConstantOverride("h_separation", 6);
			grid.AddThemeConstantOverride("v_separation", 6);
			content.AddChild(grid);

			var group = new ButtonGroup();
			foreach (var option in System.Enum.GetValues<T>())
			{
				var button = CreateButton(group);
				button.ButtonPressed = option.Equals(getSelected());
				button.Pressed += () =>
				{
					setSelected(option);
					onChanged();
				};
				grid.AddChild(button);
				_buttons[option] = button;
			}

			_descriptionLabel = UiTheme.CreateLabel("", 13, UiTheme.MutedText);
			_descriptionLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			content.AddChild(_descriptionLabel);

			_fitLabel = UiTheme.CreateLabel("", 14);
			content.AddChild(_fitLabel);

			_matchupLabel = UiTheme.CreateLabel("", 14);
			content.AddChild(_matchupLabel);
		}

		/// <param name="fit">Roster fit for each option, in points per game.</param>
		/// <param name="matchup">Matchup value against the next opponent for each option, or null if there's no next game.</param>
		/// <param name="matchupContext">e.g. "vs LAL's Perimeter offense".</param>
		/// <param name="boost">The coach's perk applied to a strategy's value (shown values include it).</param>
		public void Refresh(
			System.Collections.Generic.IReadOnlyDictionary<T, double> fit,
			System.Collections.Generic.IReadOnlyDictionary<T, double>? matchup,
			string matchupContext,
			System.Func<double, double> boost)
		{
			// The ★ marks the option that suits this roster best on average (roster fit only;
			// the matchup against the next opponent is shown separately and doesn't count). Some options are
			// marked down for a hidden cost, e.g. Press's injury risk.
			var best = _buttons.Keys.OrderByDescending(option => _recommendationScore(option, fit[option])).First();

			foreach (var (option, button) in _buttons)
				button.Text = option.Equals(best) ? $"{_name(option)}  ★" : _name(option);

			var selected = _getSelected();
			_descriptionLabel.Text = _description(selected);

			double selectedFit = boost(fit[selected]);
			_fitLabel.Text = $"Roster fit: {ValueText(selectedFit)}";
			_fitLabel.AddThemeColorOverride("font_color", ValueColor(selectedFit));

			_matchupLabel.Visible = matchup is not null;
			if (matchup is not null)
			{
				// Shown as the total effect against this opponent: roster fit + matchup.
				double total = boost(fit[selected] + matchup[selected]);
				_matchupLabel.Text = $"Matchup {matchupContext}: {ValueText(total)}";
				_matchupLabel.AddThemeColorOverride("font_color", ValueColor(total));
			}
		}

		private static Button CreateButton(ButtonGroup group)
		{
			var button = new Button
			{
				ToggleMode = true,
				ButtonGroup = group,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				CustomMinimumSize = new Vector2(0, 34),
			};
			button.AddThemeFontSizeOverride("font_size", 15);

			// The selected option is filled with the accent color so it's obvious at a glance.
			button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.RowEven, cornerRadius: 4, border: UiTheme.Border));
			button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.RowEven.Lightened(0.08f), cornerRadius: 4, border: UiTheme.Border));
			button.AddThemeStyleboxOverride("pressed", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 4));
			button.AddThemeStyleboxOverride("hover_pressed", UiTheme.CreateBox(UiTheme.Accent.Lightened(0.1f), cornerRadius: 4));
			button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
			button.AddThemeColorOverride("font_color", UiTheme.Text);
			button.AddThemeColorOverride("font_hover_color", UiTheme.Text);
			button.AddThemeColorOverride("font_pressed_color", Colors.Black);
			button.AddThemeColorOverride("font_hover_pressed_color", Colors.Black);
			return button;
		}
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

		// Injured players can't play; the hub won't simulate until their minutes are 0.
		var injured = Lineup.InjuredWithMinutes(_team, NextGameDate);
		_injuryWarning.Visible = injured.Count > 0;
		_injuryWarning.Text = injured.Count == 0 ? "" :
			$"Injured players can't play: set {string.Join(", ", injured.Select(p => p.ShortName))} to 0 minutes " +
			"(or use Auto-assign) before the next game.";

		// Fit depends on who plays and for how long, so keep it current as sliders move.
		RefreshStrategyPanels();

		_backButton.Disabled = !valid;
		_backButton.TooltipText = valid
			? ""
			: $"Assign exactly {Lineup.TeamMinutesPerGame} total minutes before leaving.";
	}

	/// <summary>Lays out one row's cells using the shared column widths, so headers and rows line up.</summary>
	private static HBoxContainer BuildCells(Control name, Label position, Label overall, Control minutes, Label minutesValue)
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
