using Godot;

/// <summary>
/// Shown when the user presses Simulate Game with an offense or defense rated "Bad" against the
/// next opponent: Coach Johnson points out the problem, and the user can fix it or play anyway.
/// </summary>
public partial class StrategyWarningScreen : BaseScreen
{
	private const float CharactersPerSecond = 55f;

	public override void _Ready()
	{
		// Normally opened from the hub. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		var team = GameSession.SelectedTeam ??= league.Teams[0];

		GetNode<PanelContainer>("%HeaderBar").AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(team.Colors.Primary, cornerRadius: 6, paddingHorizontal: 12, paddingVertical: 10));
		var title = GetNode<Label>("%TitleLabel");
		title.Text = "Before Tip-Off";
		title.AddThemeColorOverride("font_color", team.Colors.TextOnPrimary);

		var bubbleStyle = UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 14,
			paddingHorizontal: 28, paddingVertical: 24, border: UiTheme.Border);
		bubbleStyle.BorderWidthLeft = 4;
		bubbleStyle.BorderColor = UiTheme.Accent;
		GetNode<PanelContainer>("%SpeechBubble").AddThemeStyleboxOverride("panel", bubbleStyle);

		GetNode<Label>("%NameTag").Text = CoachConversationScreen.AssistantCoachName;
		GetNode<TextureRect>("%CoachImage").Texture = GD.Load<Texture2D>("res://Scripts/Assets/AssistantCoachConfused.png");

		// Nothing to warn about (e.g. run on its own): say so rather than show an empty bubble.
		string message = BuildWarning(team, league.Season)
			?? $"Game plan looks good to me, {GameSession.Coach?.AddressedAs ?? "Coach"}.";

		var label = GetNode<Label>("%MessageLabel");
		label.Text = message;
		label.VisibleRatio = 0f;
		CreateTween().TweenProperty(label, "visible_ratio", 1.0f, message.Length / CharactersPerSecond);

		GetNode<Button>("%StrategyButton").Pressed += () => ChangeScreen("GameStrategyScreen");
		GetNode<Button>("%SimulateButton").Pressed += PlayNextGame;
	}

	/// <summary>
	/// What Coach Johnson says about the team's offense or defense being rated "Bad" against
	/// its next opponent, or null if both are fine (or there's no next game).
	/// </summary>
	public static string? BuildWarning(Team team, Season season)
	{
		if (season.UpcomingGameFor(team) is not { } game)
			return null;

		var opponent = game.OpponentOf(team);
		// Same totals (roster fit + matchup) the Game Strategy screen shows on its matchup lines.
		bool badOffense = StrategyMatchup.IsBad(StrategyMatchup.OffenseTotal(team, opponent, game.Date));
		bool badDefense = StrategyMatchup.IsBad(StrategyMatchup.DefenseTotal(team, opponent, game.Date));
		if (!badOffense && !badDefense)
			return null;

		string coach = GameSession.Coach?.AddressedAs ?? "Coach";
		string offense = team.OffensiveStrategy.DisplayName();
		string defense = team.DefensiveStrategy.DisplayName();
		string theirOffense = opponent.OffensiveStrategy.DisplayName();
		string theirDefense = opponent.DefensiveStrategy.DisplayName();

		string problem = (badOffense, badDefense) switch
		{
			(true, true) =>
				$"the {opponent.Name} are running a {theirDefense} defense, which shuts down our {offense} offense. " +
				$"And they're running a {theirOffense} offense, which is going to carve up our {defense}.",
			(true, false) =>
				$"the {opponent.Name} are running a {theirDefense} defense, and that's exactly the kind of defense " +
				$"that gives our {offense} offense trouble.",
			_ =>
				$"the {opponent.Name} are running a {theirOffense} offense, and our {defense} " +
				"is just about the worst thing we could throw at it.",
		};

		return $"Uh, {coach}... are you sure about this game plan? I was looking over the scouting report, and {problem} " +
			"Might be worth another look before tip-off.";
	}
}
