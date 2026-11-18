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

		string coach = GameSession.Coach is { } c ? $"  ·  Head Coach {c.FullName}" : "";
		GetNode<Label>("%SeasonLabel").Text = $"{_season.DisplayName} Regular Season  ·  {_team.FullName}{coach}";

		// Arriving at the hub (new game, after changing strategy, returning from any screen) saves the game.
		GameSession.AutoSave();
		GetNode<PanelContainer>("%NextGameCard").AddThemeStyleboxOverride("panel", UiTheme.CreateBox(
			UiTheme.PopupBackground, cornerRadius: 10, paddingHorizontal: 32, paddingVertical: 24, border: UiTheme.Border));

		Refresh();

		GetNode<Button>("%ScheduleButton").Pressed += () => ChangeScreen("ScheduleScreen");
		GetNode<Button>("%GameStrategyButton").Pressed += () => ChangeScreen("GameStrategyScreen");
		GetNode<Button>("%ViewRosterButton").Pressed += () => ChangeScreen("RosterScreen");
	}

	/// <summary>Updates the date and next-game card to match the current state of the season.</summary>
	private void Refresh()
	{
		GetNode<Label>("%DateLabel").Text =
			_season.CurrentDate.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);
		UpdateRecord();
		BuildNextGameCard();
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

		var game = _season.NextGameFor(_team);
		if (game is null)
		{
			content.AddChild(UiTheme.CreateLabel("The regular season is complete.", 24, alignment: HorizontalAlignment.Center));
			return;
		}

		int gameNumber = _season.GamesFor(_team).TakeWhile(g => g != game).Count() + 1;
		bool isHome = game.IsHome(_team);
		var opponent = game.OpponentOf(_team);
		string gameDate = game.Date.ToString("dddd, MMMM d", CultureInfo.InvariantCulture);

		content.AddChild(UiTheme.CreateLabel("NEXT GAME", 16, UiTheme.Accent, HorizontalAlignment.Center));
		content.AddChild(UiTheme.CreateLabel(
			$"{gameDate}  ·  Game {gameNumber} of {ScheduleGenerator.GamesPerTeam}",
			18, UiTheme.MutedText, HorizontalAlignment.Center));

		// "Rockets vs Lakers" at home, "Rockets @ Lakers" on the road.
		var matchup = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		matchup.AddThemeConstantOverride("separation", 20);
		matchup.AddChild(CreateTeamBlock(_team));
		matchup.AddChild(UiTheme.CreateLabel(isHome ? "vs" : "@", 30, UiTheme.MutedText, HorizontalAlignment.Center));
		matchup.AddChild(CreateTeamBlock(opponent));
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

		var simulateButton = new Button { Text = "Simulate Game", CustomMinimumSize = new Vector2(260, 56), Disabled = blocked };
		simulateButton.AddThemeFontSizeOverride("font_size", 24);
		simulateButton.Pressed += OnSimulateGamePressed;
		buttons.AddChild(simulateButton);

		var skipButton = new Button { Text = "Skip Forward", CustomMinimumSize = new Vector2(200, 56), Disabled = blocked };
		skipButton.AddThemeFontSizeOverride("font_size", 20);
		skipButton.Pressed += () => SkipForwardPopup.Show(this, _season, _team, OnSkipForwardChosen);
		buttons.AddChild(skipButton);

		if (blocked)
		{
			var fixButton = new Button { Text = "Fix Rotation", CustomMinimumSize = new Vector2(200, 56) };
			fixButton.AddThemeFontSizeOverride("font_size", 20);
			fixButton.Pressed += () => ChangeScreen("GameStrategyScreen");
			buttons.AddChild(fixButton);
		}
	}

	/// <summary>
	/// Simulates everything through the chosen date, then updates the hub. No results popup,
	/// but any injuries or recoveries (or an early stop for an injured player with minutes) are reported.
	/// </summary>
	private void OnSkipForwardChosen(DateOnly endDate)
	{
		if (!GameSession.CanSimulateNextGame)
			return;

		var result = GameSession.SimulateThrough(endDate);
		GameSession.AutoSave();
		Refresh();

		if (result.StoppedForInjury || !result.Injuries.IsEmpty)
			ShowInjuryReport(result.Injuries, result.StoppedForInjury, result.GamesPlayed);
	}

	private void ShowInjuryReport(InjuryReport report, bool stoppedForInjury, int gamesPlayed) =>
		InjuryReportPopup.Show(this, report, _team, stoppedForInjury, gamesPlayed,
			() => ChangeScreen("GameStrategyScreen"));

	/// <summary>A block in the team's colors showing city and team name.</summary>
	private static Control CreateTeamBlock(Team team)
	{
		var textColor = team.Colors.TextOnPrimary;

		var block = new PanelContainer { CustomMinimumSize = new Vector2(260, 0) };
		block.AddThemeStyleboxOverride("panel", UiTheme.CreateBox(
			team.Colors.Primary, cornerRadius: 8, paddingHorizontal: 16, paddingVertical: 12, border: UiTheme.Border));

		var text = new VBoxContainer();
		text.AddThemeConstantOverride("separation", 0);
		text.AddChild(UiTheme.CreateLabel(team.City, 16, textColor with { A = 0.85f }, HorizontalAlignment.Center));
		text.AddChild(UiTheme.CreateLabel(team.Name, 26, textColor, HorizontalAlignment.Center));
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
}