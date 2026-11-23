using System;
using System.Globalization;
using System.Linq;
using Godot;

public partial class MainHubScreen : BaseScreen
{
	private Team _team = null!;
	private Season _season = null!;

	public override void _Ready()
	{
		// Normally a game is in progress already. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		_team = GameSession.SelectedTeam ??= league.Teams[0];
		_season = league.Season;

		// Arriving at the hub (new game, after changing strategy, returning from any screen) saves the game.
		GameSession.EnsurePlayoffsStarted();
		GameSession.AutoSave();

		// The first time the team makes the postseason, Coach Johnson explains how it works.
		if (ShouldShowPlayoffIntro())
		{
			Callable.From(() => ChangeScreen("PlayoffIntroScreen")).CallDeferred();
			return;
		}

		SetUpBackdrop();

		GetNode<PanelContainer>("%NextGameCard").AddThemeStyleboxOverride("panel", UiTheme.CreateBox(
			UiTheme.PopupBackground, cornerRadius: 10, paddingHorizontal: 32, paddingVertical: 24, border: UiTheme.Border));

		Refresh();

		// Each opens a page of links: My Team (roster, game strategy), League (schedule, standings, awards race),
		// Coach's Office (perks).
		GetNode<Button>("%MyTeamButton").Pressed += () => ChangeScreen("MyTeamScreen");
		GetNode<Button>("%LeagueButton").Pressed += () => ChangeScreen("LeagueScreen");
		GetNode<Button>("%CoachButton").Pressed += () => ChangeScreen("CoachOfficeScreen");
		AddMainMenuButton();

		// Back from a game that moved the calendar into the trade deadline's week.
		if (TakeTradeDeadlineNotice())
			Callable.From(() => ShowTradeDeadlineNotice()).CallDeferred();
	}

	/// <summary>
	/// The office backdrop with a dark top-to-bottom fade over it (like the title screen's): darkest behind the
	/// date at the top (over the bright ceiling lights) and the buttons at the bottom (over the desk), lighter
	/// through the middle where the room shows around the next-game card. The header text gets a dark outline too.
	/// </summary>
	private void SetUpBackdrop()
	{
		var dark = new Color(0.03f, 0.04f, 0.07f);
		GetNode<TextureRect>("%Shade").Texture = new GradientTexture2D
		{
			Gradient = new Gradient
			{
				Offsets = new[] { 0f, 0.22f, 0.5f, 0.8f, 1f },
				Colors = new[]
				{
					dark with { A = 0.78f },
					dark with { A = 0.5f },
					dark with { A = 0.35f },
					dark with { A = 0.5f },
					dark with { A = 0.75f },
				},
			},
			FillFrom = new Vector2(0, 0),
			FillTo = new Vector2(0, 1),
			Width = 4,
			Height = 256,
		};

		foreach (var name in new[] { "%DateLabel", "%SeasonLabel", "%RecordLabel" })
		{
			var label = GetNode<Label>(name);
			label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
			label.AddThemeConstantOverride("outline_size", 5);
		}
	}

	/// <summary>A "Main Menu" button in the top-left corner: saves the game, then goes back to the title screen.</summary>
	private void AddMainMenuButton()
	{
		var button = new Button
		{
			Text = "Main Menu",
			CustomMinimumSize = new Vector2(140, 40),
			TooltipText = "Save the game and return to the title screen.",
		};
		button.AddThemeFontSizeOverride("font_size", 17);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		// Pinned to the top-left, inside the screen's margins.
		button.SetAnchorsPreset(LayoutPreset.TopLeft);
		button.Position = new Vector2(32, 24);
		button.Pressed += () =>
		{
			GameSession.AutoSave();
			ChangeScreen("WelcomeScreen");
		};
		AddChild(button);
	}

	/// <summary>
	/// The Coach's Office button lights up in the accent color while there are perk points to spend
	/// (the first comes at level 2).
	/// </summary>
	private void UpdateCoachButton()
	{
		var button = GetNode<Button>("%CoachButton");
		if (GameSession.Coach is not { } coach)
			return;
		int points = coach.UnspentPoints;
		button.Text = points > 0 ? "Coach's Office  ·  !" : "Coach's Office";
		button.TooltipText = points > 0
			? $"You have {points} perk point{(points == 1 ? "" : "s")} to spend."
			: "Your perks and coaching career.";
		if (points > 0)
		{
			button.AddThemeStyleboxOverride("normal", UiTheme.CreateBox(UiTheme.Accent, cornerRadius: 4));
			button.AddThemeStyleboxOverride("hover", UiTheme.CreateBox(UiTheme.Accent.Lightened(0.1f), cornerRadius: 4));
			button.AddThemeColorOverride("font_color", Colors.Black);
			button.AddThemeColorOverride("font_hover_color", Colors.Black);
		}
		else
		{
			button.RemoveThemeStyleboxOverride("normal");
			button.RemoveThemeStyleboxOverride("hover");
			button.RemoveThemeColorOverride("font_color");
			button.RemoveThemeColorOverride("font_hover_color");
		}
	}

	/// <summary>Updates the date and next-game card to match the current state of the season.</summary>
	private void Refresh()
	{
		string coach = GameSession.Coach is { } c ? $"  ·  Head Coach {c.FullName}" : "";
		GetNode<Label>("%SeasonLabel").Text = $"{_season.PhaseName}  ·  {_team.FullName}{coach}";
		GetNode<Label>("%DateLabel").Text =
			_season.CurrentDate.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);
		UpdateRecord();
		BuildNextGameCard();
		UpdateCoachButton();
		ShowTutorialTip();
	}

	/// <summary>The Simulate/Play Game button on the next-game card, if there's a game to play.</summary>
	private Button? _simulateButton;

	/// <summary>Coach Johnson's tour: on the hub he points the user at the next screen to visit.</summary>
	private void ShowTutorialTip()
	{
		CoachTip.Clear(this);
		var card = GetNode<PanelContainer>("%NextGameCard");
		card.Visible = true;
		if (!Tutorial.IsActive)
			return;

		// The roster has been seen: on to Game Strategy.
		if (Tutorial.Step == TutorialStep.LeaveRoster)
			Tutorial.Advance(TutorialStep.OpenStrategy);
		// The first game has been played (e.g. with Skip Forward): time to wrap up.
		if (Tutorial.Step == TutorialStep.PlayFirstGame && _season.GamesFor(_team).Any(g => g.IsPlayed))
			Tutorial.Advance(TutorialStep.WrapUp);

		// While he's showing the user around, the next-game card is hidden and he takes over the middle of the screen.
		const int bigWidth = 1000;
		const int bigFont = 21;
		var bigImage = new Vector2(250, 300);
		const int width = 250; // fits beside the next-game card
		switch (Tutorial.Step)
		{
			case TutorialStep.OpenRoster or TutorialStep.ViewPlayer:
				card.Visible = false;
				CoachTip.Show(this, TipCorner.Center, bigWidth, Tutorial.HandInPocket, Tutorial.OpenRosterText,
						allowSkip: true, onSkip: Refresh, fontSize: bigFont, imageSize: bigImage)
					.Highlight(GetNode<Button>("%MyTeamButton"));
				break;
			case TutorialStep.OpenStrategy or TutorialStep.Rotation or TutorialStep.Strategies:
				card.Visible = false;
				CoachTip.Show(this, TipCorner.Center, bigWidth, Tutorial.Confident, Tutorial.OpenStrategyHubText,
						fontSize: bigFont, imageSize: bigImage)
					.Highlight(GetNode<Button>("%MyTeamButton"));
				break;
			case TutorialStep.PlayFirstGame:
				CoachTip.Show(this, TipCorner.MiddleRight, width, Tutorial.Welcome, Tutorial.PlayFirstGameText)
					.Highlight(_simulateButton);
				break;
			case TutorialStep.WrapUp:
				CoachTip.Show(this, TipCorner.MiddleRight, width, Tutorial.Confident, Tutorial.WrapUpText,
					"Got It", () => { Tutorial.Finish(); CoachTip.Clear(this); });
				break;
		}
	}

	/// <summary>e.g. "13-6  ·  4th in the Western Conference  ·  2 GB".</summary>
	private void UpdateRecord()
	{
		var label = GetNode<Label>("%RecordLabel");
		var standings = _season.Standings(_team.Conference);
		var record = standings.First(r => r.Team == _team);

		if (record.GamesPlayed == 0)
		{
			label.Text = $"0-0  ·  {_team.Conference} Conference";
			return;
		}

		int rank = standings.IndexOf(record) + 1;
		double gamesBehind = record.GamesBehind(standings[0]);
		string behind = gamesBehind <= 0
			? "Conference leader"
			: $"{gamesBehind.ToString("0.#", CultureInfo.InvariantCulture)} GB";

		label.Text = $"{record.Display}  ·  {Ordinal(rank)} in the {_team.Conference} Conference  ·  {behind}";
	}

	/// <summary>1 → "1st", 2 → "2nd", 11 → "11th", etc.</summary>
	private static string Ordinal(int n)
	{
		string suffix = (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch
		{
			1 => "st",
			2 => "nd",
			3 => "rd",
			_ => "th",
		};
		return $"{n}{suffix}";
	}

	private void BuildNextGameCard()
	{
		var card = GetNode<PanelContainer>("%NextGameCard");
		foreach (var child in card.GetChildren())
		{
			card.RemoveChild(child);
			child.QueueFree();
		}

		var content = new VBoxContainer();
		content.AddThemeConstantOverride("separation", 14);
		card.AddChild(content);
		_simulateButton = null;

		var game = _season.UpcomingGameFor(_team);
		if (game is null)
		{
			BuildPostseasonStatus(content);
			return;
		}

		var playoffs = _season.Playoffs;
		bool isPostseason = playoffs is not null;
		bool isHome = game.IsHome(_team);
		var opponent = game.OpponentOf(_team);
		string gameDate = game.Date.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);

		if (playoffs is not null)
		{
			// e.g. "CONFERENCE SEMIFINALS · GAME 3" and "Celtics lead series 2-0".
			content.AddChild(UiTheme.CreateLabel((playoffs.Describe(game) ?? "Playoffs").ToUpperInvariant(), 16, UiTheme.Accent, HorizontalAlignment.Center));
			string status = playoffs.SeriesOf(game) is { } series
				? series.StatusText
				: playoffs.PlayInGameOf(game) is { Type: PlayInGameType.SevenVsEight } ? "Winner is the 7 seed" : "Win or go home";
			content.AddChild(UiTheme.CreateLabel($"{gameDate}  ·  {status}", 18, UiTheme.MutedText, HorizontalAlignment.Center));
		}
		else
		{
			int gameNumber = _season.GamesFor(_team).TakeWhile(g => g != game).Count() + 1;
			content.AddChild(UiTheme.CreateLabel("NEXT GAME", 16, UiTheme.Accent, HorizontalAlignment.Center));
			content.AddChild(UiTheme.CreateLabel(
				$"{gameDate}  ·  Game {gameNumber} of {ScheduleGenerator.GamesPerTeam}",
				18, UiTheme.MutedText, HorizontalAlignment.Center));
		}

		// "Rockets vs Lakers" at home, "Rockets @ Lakers" on the road.
		var matchup = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		matchup.AddThemeConstantOverride("separation", 20);
		matchup.AddChild(CreateTeamBlock(_team, showDetails: true));
		matchup.AddChild(UiTheme.CreateLabel(isHome ? "vs" : "@", 30, UiTheme.MutedText, HorizontalAlignment.Center));
		matchup.AddChild(CreateTeamBlock(opponent, showDetails: true));
		content.AddChild(matchup);

		content.AddChild(UiTheme.CreateLabel(
			isHome ? "Home game" : $"Away game in {opponent.City}",
			16, UiTheme.MutedText, HorizontalAlignment.Center));

		// Scouting: what the opponent runs, so the user can set their strategy to match.
		content.AddChild(UiTheme.CreateLabel(
			$"{opponent.Name}: {opponent.OffensiveStrategy.DisplayName()} offense  ·  {opponent.DefensiveStrategy.DisplayName()} defense",
			16, UiTheme.Text, HorizontalAlignment.Center));

		// No game can be played while an injured player still has minutes in the rotation.
		var injuredWithMinutes = Lineup.InjuredWithMinutes(_team, game.Date);
		bool blocked = injuredWithMinutes.Count > 0;
		if (blocked)
		{
			string names = string.Join(", ", injuredWithMinutes.Select(p => p.ShortName));
			string verb = injuredWithMinutes.Count == 1 ? "is injured but still has" : "are injured but still have";
			var warning = UiTheme.CreateLabel(
				$"{names} {verb} minutes. Update the rotation in Game Strategy before playing.",
				16, UiTheme.Injury, HorizontalAlignment.Center);
			warning.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			content.AddChild(warning);
		}

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride("separation", 16);
		content.AddChild(buttons);

		var simulateButton = new Button { Text = isPostseason ? "Play Game" : "Simulate Game", CustomMinimumSize = new Vector2(260, 56), Disabled = blocked };
		simulateButton.AddThemeFontSizeOverride("font_size", 24);
		simulateButton.Pressed += OnSimulateGamePressed;
		buttons.AddChild(simulateButton);
		_simulateButton = simulateButton;

		if (isPostseason)
		{
			// Every postseason game is coached one at a time, so there's no Skip Forward.
			buttons.AddChild(CreateButton("View Bracket", () => ChangeScreen("PlayoffBracketScreen")));
		}
		else
		{
			// Skip Forward stays available: it handles injuries itself with Auto-assign.
			buttons.AddChild(CreateButton("Skip Forward", () => SkipForwardPopup.Show(this, _season, _team, OnSkipForwardChosen)));
			// (Includes Simulate to Trade Deadline until the deadline arrives.)
		}

		if (blocked)
		{
			var fixButton = new Button { Text = "Fix Rotation", CustomMinimumSize = new Vector2(200, 56) };
			fixButton.AddThemeFontSizeOverride("font_size", 20);
			fixButton.Pressed += () => ChangeScreen("GameStrategyScreen");
			buttons.AddChild(fixButton);
		}
	}

	/// <summary>
	/// Simulates everything through the chosen date (injuries handled with Auto-assign along the way),
	/// then updates the hub. No results screen, but any injuries or recoveries are reported.
	/// </summary>
	private void OnSkipForwardChosen(DateOnly endDate, bool toTradeDeadline)
	{
		var result = GameSession.SimulateThrough(endDate);
		GameSession.AutoSave();
		// Simulating to the deadline on purpose doesn't need a reminder that it's deadline week.
		if (toTradeDeadline)
			GameSession.TradeDeadlineWeekReached = false;

		// Reaching the postseason for the first time: Coach Johnson's intro comes first.
		if (ShouldShowPlayoffIntro())
		{
			ChangeScreen("PlayoffIntroScreen");
			return;
		}
		Refresh();

		// Popups one after another: deadline week, then injuries, then a level-up. Any that sends the user to
		// another screen stops the rest.
		var popups = new System.Collections.Generic.List<Func<PopupPanel>>();
		bool leaving = false;
		if (TakeTradeDeadlineNotice())
			popups.Add(() => ShowTradeDeadlineNotice(() => leaving = true));
		if (!result.Injuries.IsEmpty || result.RotationAutoAssigned)
		{
			popups.Add(() => InjuryReportPopup.Show(this, result.Injuries, _team, result.RotationAutoAssigned, () =>
			{
				leaving = true;
				ChangeScreen("GameStrategyScreen");
			}));
		}
		if (GameSession.RecentLevelsGained > 0 && GameSession.Coach is { } coach)
			popups.Add(() => LevelUpPopup.Show(this, coach, () => ChangeScreen("CoachScreen")));
		ShowInOrder(popups, 0, () => leaving);
	}

	private void ShowInOrder(System.Collections.Generic.List<Func<PopupPanel>> popups, int index, Func<bool> leaving)
	{
		if (index >= popups.Count || leaving())
			return;
		var popup = popups[index]();
		popup.PopupHide += () => Callable.From(() => ShowInOrder(popups, index + 1, leaving)).CallDeferred();
	}

	/// <summary>True (once) if the calendar has just moved into the trade deadline's week.</summary>
	private static bool TakeTradeDeadlineNotice()
	{
		bool pending = GameSession.TradeDeadlineWeekReached;
		GameSession.TradeDeadlineWeekReached = false;
		return pending && GameSession.League is { } league && TradeManager.IsTradingOpen(league);
	}

	/// <summary>"It's trade deadline week": when the deadline is, with a shortcut to the Trades screen.</summary>
	private PopupPanel ShowTradeDeadlineNotice(Action? onGoToTrades = null)
	{
		var deadline = TradeManager.TradeDeadline(_season);
		int days = deadline.DayNumber - _season.CurrentDate.DayNumber;
		string when = days switch
		{
			0 => "today",
			1 => "tomorrow",
			_ => $"on {deadline.ToString("dddd, MMMM d", CultureInfo.InvariantCulture)} ({days} days from now)",
		};
		return ConfirmPopup.Show(this, "Trade Deadline Week",
			$"This week is the trade deadline: it's {when}. After that, no more trades until next season. " +
			"Free agents can still be signed after the deadline.",
			confirmText: "Go to Trades", cancelText: "Later", onConfirm: () =>
			{
				onGoToTrades?.Invoke();
				ChangeScreen("TradeCenterScreen");
			});
	}

	/// <summary>
	/// A block in the team's colors showing city and team name. With <paramref name="showDetails"/>, also the
	/// team's overall and regular-season record (e.g. "84 OVR · 12-5").
	/// </summary>
	private Control CreateTeamBlock(Team team, bool showDetails = false)
	{
		var textColor = team.Colors.TextOnPrimary;

		var block = new PanelContainer { CustomMinimumSize = new Vector2(260, 0) };
		block.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(
			team.Colors.Primary, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 12, border: UiTheme.Border));

		var text = new VBoxContainer();
		text.AddThemeConstantOverride("separation", 0);
		text.AddChild(UiTheme.CreateLabel(team.City, 16, textColor with { A = 0.85f }, HorizontalAlignment.Center));
		text.AddChild(UiTheme.CreateLabel(team.Name, 26, textColor, HorizontalAlignment.Center));
		if (showDetails)
		{
			text.AddChild(UiTheme.CreateLabel($"{team.Overall} OVR  ·  {_season.RecordFor(team).Display}",
				17, textColor with { A = 0.9f }, HorizontalAlignment.Center));
		}
		block.AddChild(text);

		return block;
	}

	/// <summary>
	/// Plays the next game and opens the game summary screen. If the offense or defense is rated "Bad"
	/// against this opponent, the assistant coach's warning screen comes first.
	/// </summary>
	private void OnSimulateGamePressed()
	{
		if (StrategyWarningScreen.BuildWarning(_team, _season) is not null)
			ChangeScreen("StrategyWarningScreen");
		else
			PlayNextGame();
	}

	private static Button CreateButton(string text, Action onPressed)
	{
		var button = new Button { Text = text, CustomMinimumSize = new Vector2(200, 56) };
		button.AddThemeFontSizeOverride("font_size", 20);
		button.Pressed += onPressed;
		return button;
	}

	/// <summary>True the first time the user's team qualifies for the postseason (play-in or playoffs).</summary>
	private bool ShouldShowPlayoffIntro() =>
		_season.Playoffs is { } playoffs && playoffs.Qualified(_team)
		&& GameSession.Coach is { HasSeenPlayoffIntro: false };

	/// <summary>
	/// The card when the user has no game to play in the postseason: they missed it, were knocked out,
	/// or the champion has been crowned.
	/// </summary>
	private void BuildPostseasonStatus(VBoxContainer content)
	{
		if (_season.Offseason is { } offseason)
		{
			BuildOffseasonCard(content, offseason);
			return;
		}

		var playoffs = _season.Playoffs;
		if (playoffs is null)
		{
			content.AddChild(UiTheme.CreateLabel("The regular season is complete.", 24, alignment: HorizontalAlignment.Center));
			return;
		}

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride("separation", 16);

		if (playoffs.Champion is { } champion)
		{
			content.AddChild(UiTheme.CreateLabel($"{_season.StartYear + 1} NBA CHAMPIONS", 16, UiTheme.Accent, HorizontalAlignment.Center));
			var block = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
			block.AddChild(CreateTeamBlock(champion));
			content.AddChild(block);
			content.AddChild(UiTheme.CreateLabel(
				champion == _team ? $"Your {_team.Name} won it all!" : PostseasonOutcome(playoffs),
				18, champion == _team ? UiTheme.Accent : UiTheme.MutedText, HorizontalAlignment.Center));
			content.AddChild(buttons);
			var begin = CreateButton("Begin Offseason", OnBeginOffseasonPressed);
			begin.CustomMinimumSize = new Vector2(260, 56);
			begin.AddThemeFontSizeOverride("font_size", 24);
			buttons.AddChild(begin);
			buttons.AddChild(CreateButton("View Champion", () => ChangeScreen("ChampionshipScreen")));
			buttons.AddChild(CreateButton("View Bracket", () => ChangeScreen("PlayoffBracketScreen")));
			return;
		}

		content.AddChild(UiTheme.CreateLabel("POSTSEASON", 16, UiTheme.Accent, HorizontalAlignment.Center));
		content.AddChild(UiTheme.CreateLabel(PostseasonOutcome(playoffs), 22, UiTheme.Text, HorizontalAlignment.Center));
		content.AddChild(UiTheme.CreateLabel("The rest of the postseason can be simulated straight through to the NBA Finals.",
			16, UiTheme.MutedText, HorizontalAlignment.Center));
		content.AddChild(buttons);

		var simulate = CreateButton("Simulate Playoffs", OnSimulatePlayoffsPressed);
		simulate.CustomMinimumSize = new Vector2(260, 56);
		simulate.AddThemeFontSizeOverride("font_size", 24);
		buttons.AddChild(simulate);
		buttons.AddChild(CreateButton("View Bracket", () => ChangeScreen("PlayoffBracketScreen")));
	}

	/// <summary>e.g. "The Celtics missed the postseason (11th in the Eastern Conference)." or "...were eliminated in the First Round by the Heat."</summary>
	private string PostseasonOutcome(Playoffs playoffs)
	{
		if (!playoffs.Qualified(_team))
		{
			int rank = _season.Standings(_team.Conference).FindIndex(r => r.Team == _team) + 1;
			return $"The {_team.Name} missed the postseason ({Ordinal(rank)} in the {_team.Conference} Conference).";
		}
		if (playoffs.EliminationOf(_team) is { } elimination)
			return $"The {_team.Name} were eliminated in the {elimination.Round.DisplayName()} by the {elimination.By.Name}.";
		return $"The {_team.Name} are still alive.";
	}

	/// <summary>Starts the offseason (awards and retirements are decided now) and goes to its first step, the awards.</summary>
	private void OnBeginOffseasonPressed()
	{
		GameSession.StartOffseason();
		GameSession.AutoSave();
		ChangeScreen("AwardsScreen");
	}

	/// <summary>Screen for each offseason step, or null if that step isn't built yet.</summary>
	private static string? ScreenFor(OffseasonStage stage) => stage switch
	{
		OffseasonStage.Awards => "AwardsScreen",
		OffseasonStage.Retirements => "RetirementScreen",
		OffseasonStage.ContractExtensions => "ContractExtensionScreen",
		OffseasonStage.FreeAgency => "FreeAgencyScreen",
		OffseasonStage.Draft => "DraftScreen",
		OffseasonStage.Progression => "ProgressionScreen",
		OffseasonStage.NewSeason => "NewSeasonScreen",
		_ => null,
	};

	/// <summary>
	/// Offseason card: the list of steps (done, current, upcoming) and a button for the current one.
	/// </summary>
	private void BuildOffseasonCard(VBoxContainer content, Offseason offseason)
	{
		content.AddChild(UiTheme.CreateLabel("OFFSEASON", 16, UiTheme.Accent, HorizontalAlignment.Center));

		var steps = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		steps.AddThemeConstantOverride("separation", 4);
		content.AddChild(steps);
		foreach (var stage in Enum.GetValues<OffseasonStage>())
		{
			bool done = stage < offseason.Stage;
			bool current = stage == offseason.Stage;
			string status = done ? "Done" : current ? "Up next" : "";
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 16);
			var name = UiTheme.CreateLabel(stage.DisplayName(), 18, current ? UiTheme.Text : UiTheme.MutedText);
			name.CustomMinimumSize = new Vector2(240, 0);
			row.AddChild(name);
			row.AddChild(UiTheme.CreateLabel(status, 16, done ? new Color(0.45f, 0.85f, 0.45f) : UiTheme.Accent));
			steps.AddChild(row);
		}

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride("separation", 16);
		content.AddChild(buttons);

		var screen = ScreenFor(offseason.Stage);
		Button next;
		if (offseason.Stage == OffseasonStage.NewSeason && GameSession.Coach is { HasSeenNewSeasonTalk: true })
		{
			// Coach Johnson's new-season talk only comes the first time: after that, straight into the season.
			int year = _season.StartYear + 1;
			next = CreateButton($"Start the {year}-{(year + 1) % 100:00} Season", () =>
			{
				GameSession.StartNewSeason();
				GameSession.AutoSave();
				ChangeScreen("MainHub");
			});
		}
		else
		{
			next = CreateButton(screen is null ? $"{offseason.Stage.DisplayName()}: Coming Soon" : $"Continue: {offseason.Stage.DisplayName()}",
				() => ChangeScreen(screen!));
			next.Disabled = screen is null;
		}
		next.CustomMinimumSize = new Vector2(320, 56);
		buttons.AddChild(next);

		if (offseason.Stage > OffseasonStage.Awards && offseason.Awards.Count > 0)
			buttons.AddChild(CreateButton("View Awards", () => ChangeScreen("AwardsScreen")));
		if (offseason.Stage > OffseasonStage.Retirements)
			buttons.AddChild(CreateButton("View Retirements", () => ChangeScreen("RetirementScreen")));
	}

	/// <summary>Plays out the whole postseason and shows the champion.</summary>
	private void OnSimulatePlayoffsPressed()
	{
		GameSession.SimulateRestOfPlayoffs();
		GameSession.AutoSave();
		ChangeScreen("ChampionshipScreen");
	}
}