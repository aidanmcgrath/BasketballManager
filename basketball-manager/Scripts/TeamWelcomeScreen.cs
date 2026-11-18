using System.Collections.Generic;

/// <summary>
/// Shown after picking a team: a short multi-part conversation with the assistant coach.
/// After the last part, the user goes to the main hub.
/// </summary>
public partial class TeamWelcomeScreen : CoachConversationScreen
{
	protected override string Title(Team team) => $"Welcome to the {team.FullName}";

	protected override List<DialoguePart> BuildConversation(Team team, string coach) => new()
	{
		new("AssistantCoachWelcome.png",
			$"Welcome to {team.City}, {coach}! I'm Coach Johnson, your Assistant Coach for this season. " +
			"Great to finally meet you! The team and I have heard a lot about you..."),
		new("AssistantCoachConfused.png",
			"Come to think of it... how did you even get this job? You've never coached professional basketball at all, " +
			"you look too short to have played yourself..."),
		new("AssistantCoachShrug.png",
			"Eh, who cares. The paperwork has already been done, I'm still getting paid, plus you have a roster " +
			"full of legitimate NBA talent, so how bad could you be?"),
		new("AssistantCoachConfident.png",
			"The team is very confident in their ability to win this season, and so am I. " +
			"I'm confident that you'll help lead the team to the championship in no time!"),
	};

	protected override void OnFinished() => ChangeScreen("MainHub");
}
