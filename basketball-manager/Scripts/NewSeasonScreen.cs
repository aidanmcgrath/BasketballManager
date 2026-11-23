using System.Collections.Generic;

/// <summary>
/// The last step of the offseason: Coach Johnson looks back on last season, tells the user they've got it
/// from here (and that he's around if they need anything). Finishing the conversation starts the new season.
/// Shown only the first time; after that the hub's button starts the season directly.
/// </summary>
public partial class NewSeasonScreen : CoachConversationScreen
{
	protected override string Title(Team team)
	{
		int year = (GameSession.League?.Season.StartYear ?? LeagueFactory.FirstSeasonStartYear) + 1;
		return $"The {year}-{(year + 1) % 100:00} Season Awaits";
	}

	protected override string FinalButtonText => "Start the Season";

	protected override List<DialoguePart> BuildConversation(Team team, string coach)
	{
		var season = GameSession.League!.Season;
		return new()
		{
			new("AssistantCoachWelcome.png", $"{LastSeasonLine(team, season, coach)} " +
				"Now the offseason's a wrap. The roster's set, the rookies are settling in, and opening night is right around the corner."),
			new("AssistantCoachShrug.png",
				"Honestly? You don't need me holding your hand anymore. You know this team, you know the league... " +
				"you've got it from here, Coach."),
			new("AssistantCoachConfident.png",
				"But I'm not going anywhere. I'll be right here on the bench if you ever need anything. " +
				"Now let's go win some ball games!"),
		};
	}

	/// <summary>A line about how last season ended for the team.</summary>
	private static string LastSeasonLine(Team team, Season season, string coach)
	{
		if (season.Playoffs is not { } playoffs)
			return $"Well, {coach}, what a year.";
		if (playoffs.Champion == team)
			return $"{coach}, we're the defending champions! I still can't believe it.";
		if (playoffs.EliminationOf(team) is { } elimination)
		{
			return elimination.Round switch
			{
				PlayoffRound.Finals => $"{coach}, we came so close last year. Two more wins and we'd have had a ring.",
				PlayoffRound.ConferenceFinals => $"{coach}, a Conference Finals run last year! We were right there.",
				PlayoffRound.PlayIn => $"{coach}, last year we came up just short in the play-in. This year, we take the next step.",
				_ => $"{coach}, the {elimination.By.Name} sent us home early last year. I haven't forgotten, and neither have the guys.",
			};
		}
		return $"{coach}, missing the postseason last year stung. This year we change that.";
	}

	protected override void OnFinished()
	{
		// He only gives this talk once; later offseasons go straight to the new season (see MainHubScreen).
		if (GameSession.Coach is { } coach)
			coach.HasSeenNewSeasonTalk = true;
		GameSession.StartNewSeason();
		GameSession.AutoSave();
		ChangeScreen("MainHub");
	}
}
