using System.Globalization;
using System.Linq;
using Godot;

/// <summary>
/// The end of the postseason: the NBA champion, how they won the Finals, the Finals MVP,
/// and how the user's season ended.
/// </summary>
public partial class ChampionshipScreen : BaseScreen
{
	private static readonly Color WinColor = new(0.45f, 0.85f, 0.45f);

	public override void _Ready()
	{
		// Normally the playoffs have just finished. The fallbacks let this scene be run on its own with F6.
		var league = GameSession.League ?? GameSession.StartNewGame();
		var team = GameSession.SelectedTeam ??= league.Teams[0];
		var season = league.Season;
		if (!season.IsRegularSeasonComplete)
			GameSession.SimulateThrough(season.Games[^1].Date);
		GameSession.EnsurePlayoffsStarted();
		if (season.Playoffs is { IsComplete: false })
			GameSession.SimulateRestOfPlayoffs();

		var playoffs = season.Playoffs!;
		var finals = playoffs.Finals!;
		var champion = playoffs.Champion!;
		var runnerUp = finals.Loser!;

		var content = GetNode<VBoxContainer>("%Content");
		content.Alignment = BoxContainer.AlignmentMode.Center;

		var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(760, 0) };
		column.AddThemeConstantOverride("separation", 14);
		content.AddChild(column);

		column.AddChild(UiTheme.CreateLabel($"{season.StartYear + 1} NBA CHAMPIONS", 22, UiTheme.Accent, HorizontalAlignment.Center));

		// The champion in their colors.
		var banner = new PanelContainer();
		var bannerStyle = UiTheme.CreateBox(champion.Colors.Primary, cornerRadius: 12, paddingHorizontal: 24, paddingVertical: 20);
		bannerStyle.BorderColor = champion.Colors.Secondary;
		bannerStyle.SetBorderWidthAll(4);
		banner.AddThemeStyleboxOverride("panel", bannerStyle);
		var bannerText = new VBoxContainer();
		bannerText.AddThemeConstantOverride("separation", 0);
		bannerText.AddChild(UiTheme.CreateLabel(champion.City, 24, champion.Colors.TextOnPrimary with { A = 0.85f }, HorizontalAlignment.Center));
		bannerText.AddChild(UiTheme.CreateLabel(champion.Name, 56, champion.Colors.TextOnPrimary, HorizontalAlignment.Center));
		banner.AddChild(bannerText);
		column.AddChild(banner);

		column.AddChild(UiTheme.CreateLabel(
			$"Defeated the {runnerUp.FullName} {finals.WinsFor(champion)}-{finals.WinsFor(runnerUp)} in the NBA Finals",
			20, UiTheme.Text, HorizontalAlignment.Center));

		if (BuildFinalsMvp(finals, champion) is { } mvp)
			column.AddChild(mvp);

		// How the user's season ended.
		string outcome;
		Color outcomeColor = UiTheme.MutedText;
		if (champion == team)
		{
			outcome = $"Congratulations, {GameSession.Coach?.AddressedAs ?? "Coach"}! Your {team.Name} are NBA champions!";
			outcomeColor = UiTheme.Accent;
		}
		else if (runnerUp == team)
			outcome = $"Your {team.Name} fell just short, losing in the NBA Finals.";
		else if (playoffs.EliminationOf(team) is { } elimination)
			outcome = $"Your {team.Name} were eliminated in the {elimination.Round.DisplayName()} by the {elimination.By.Name}.";
		else
			outcome = $"Your {team.Name} missed the postseason.";
		var outcomeLabel = UiTheme.CreateLabel(outcome, 18, outcomeColor, HorizontalAlignment.Center);
		outcomeLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		column.AddChild(outcomeLabel);

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride("separation", 16);
		column.AddChild(buttons);
		foreach (var (text, screen) in new[] { ("View Bracket", "PlayoffBracketScreen"), ("Back to Hub", "MainHub") })
		{
			var button = new Button { Text = text, CustomMinimumSize = new Vector2(200, 50) };
			button.AddThemeFontSizeOverride("font_size", 20);
			button.Pressed += () => ChangeScreen(screen);
			buttons.AddChild(button);
		}
	}

	/// <summary>
	/// Finals MVP: the champion's player with the best average Game Score in the Finals,
	/// shown with their per-game averages for the series.
	/// </summary>
	private static Control? BuildFinalsMvp(PlayoffSeries finals, Team champion)
	{
		var lines = finals.Games
			.Where(g => g.IsPlayed)
			.Select(g => g.StatsFor(champion)!)
			.SelectMany(stats => stats.Players)
			.Where(l => l.Minutes > 0)
			.GroupBy(l => l.Player)
			.OrderByDescending(group => group.Average(l => l.GameScore))
			.FirstOrDefault();
		if (lines is null)
			return null;

		var player = lines.Key;
		string Avg(System.Func<PlayerGameStats, int> stat) =>
			lines.Average(l => stat(l)).ToString("0.0", CultureInfo.InvariantCulture);

		var cardStyle = UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 20, paddingVertical: 12, border: UiTheme.Border);
		cardStyle.BorderColor = champion.Colors.Primary;
		cardStyle.BorderWidthLeft = 6;
		var card = new PanelContainer();
		card.AddThemeStyleboxOverride("panel", cardStyle);

		var body = new VBoxContainer();
		body.AddThemeConstantOverride("separation", 2);
		card.AddChild(body);
		body.AddChild(UiTheme.CreateLabel("FINALS MVP", 14, UiTheme.Accent, HorizontalAlignment.Center));
		body.AddChild(UiTheme.CreateLabel($"{player.FullName}  ·  {player.Position.Abbreviation()}", 26, UiTheme.Text, HorizontalAlignment.Center));
		body.AddChild(UiTheme.CreateLabel(
			$"{Avg(l => l.Points)} PPG   ·   {Avg(l => l.Rebounds)} RPG   ·   {Avg(l => l.Assists)} APG",
			18, WinColor, HorizontalAlignment.Center));
		return card;
	}
}
