using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Shown the first time the user's team makes the postseason: Coach Johnson congratulates them and
/// explains how the play-in (if they're in it) and the playoffs work.
/// </summary>
public partial class PlayoffIntroScreen : CoachConversationScreen
{
	private const string Image = "AssistantCoachConfident.png";

	protected override string Title(Team team) => "Postseason Bound!";

	protected override List<DialoguePart> BuildConversation(Team team, string coach)
	{
		var season = GameSession.League!.Season;
		int rank = season.Standings(team.Conference).FindIndex(r => r.Team == team) + 1;
		string conference = $"{team.Conference} Conference";
		string ordinal = Ordinal(rank);

		var parts = new List<DialoguePart>();

		if (rank <= Playoffs.PlayoffSeeds)
		{
			parts.Add(new(Image,
				$"{coach}, we did it! The {team.Name} are headed to the playoffs as the {ordinal} seed in the {conference}! " +
				"I'll be honest, I had my doubts about you, but you proved me wrong."));
		}
		else
		{
			parts.Add(new(Image,
				$"{coach}, we're in the postseason! We finished {ordinal} in the {conference}, which puts us in the Play-In Tournament. " +
				"Not the easiest road, but we're still alive, and that's all that matters."));

			// What the play-in means for this seed specifically.
			parts.Add(new(Image, rank <= 8
				? "Win our play-in game and we're in the playoffs. Lose, and we get one more chance for the last spot."
				: "The play-in is win or go home: we need two straight wins to make the playoffs."));
		}

		parts.Add(new(Image,
			"Every playoff round is a best-of-seven series, and four series wins makes us champions. " +
			"Lose a series, and our season is over. Let's go get a ring!"));

		return parts;
	}

	protected override void OnFinished()
	{
		if (GameSession.Coach is { } coach)
			coach.HasSeenPlayoffIntro = true;
		GameSession.AutoSave();
		ChangeScreen("MainHub");
	}

	private static string Ordinal(int n)
	{
		string suffix = (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
		return $"{n}{suffix}";
	}
}
