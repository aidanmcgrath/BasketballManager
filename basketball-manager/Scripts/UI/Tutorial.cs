/// <summary>
/// Coach Johnson's first-game tour: after the welcome conversation, he walks the user into My Team, through the
/// Roster (and a player's full ratings card) and the Game Strategy screen (rotation, then strategies), back to
/// the hub for their first game, then lets them know he'll pop in when new things come up.
///
/// Progress is saved on the coach (<see cref="Coach.TutorialStep"/>). Each screen in the tour asks for the
/// current step and shows the matching <see cref="CoachTip"/>; the lines and pictures live here.
/// </summary>
public static class Tutorial
{
	// Pictures of Coach Johnson (Scripts/Assets). Consecutive tips use different ones.
	public const string HandInPocket = "AssistantCoachHandInPocket.png";
	public const string Welcome = "AssistantCoachWelcome.png";
	public const string Shrug = "AssistantCoachShrug.png";
	public const string Confident = "AssistantCoachConfident.png";
	public const string Confused = "AssistantCoachConfused.png";

	/// <summary>The current step (Done when there's no coach, e.g. a scene run on its own).</summary>
	public static TutorialStep Step => GameSession.Coach?.TutorialStep ?? TutorialStep.Done;

	public static bool IsActive => Step != TutorialStep.Done;

	/// <summary>Moves the tour to <paramref name="step"/> and saves, so it picks up in the same place after a reload.</summary>
	public static void Advance(TutorialStep step)
	{
		if (GameSession.Coach is not { } coach || coach.TutorialStep == step)
			return;
		coach.TutorialStep = step;
		GameSession.AutoSave();
	}

	/// <summary>Ends the tour (finished or skipped).</summary>
	public static void Finish() => Advance(TutorialStep.Done);

	private static string CoachName => GameSession.Coach?.AddressedAs ?? "Coach";

	// ---------------------------------------------------------------------
	// Lines
	// ---------------------------------------------------------------------

	public static string OpenRosterText =>
		"Alright Coach, this is the main screen. Here, you'll find links to everything you need to be successful " +
		"in this league. First thing's first, let's go meet the team.";

	public static string MyTeamRosterText =>
		"This is My Team: your roster, your game plan, and down the road, trades and free agency. " +
		"Let's start by meeting the guys. Click Roster.";

	public static string OpenStrategyHubText =>
		"Now for the fun part: the game plan. Head into My Team.";

	/// <summary>On the roster, before the player card: what the Morale column means (shown with a Next button).</summary>
	public static string MoraleText =>
		"See that Morale column? That's how happy each guy is, and happy players play better. Wins lift it, losses " +
		"drag it down, and your best players expect real minutes, so they'll sour if they're stuck on the bench. " +
		"You may notice it's a bit low right now... the players aren't exactly thrilled to have someone with so little " +
		"experience as their head coach, but hey, I'm sure you'll win them over.";

	public static string ViewPlayerText =>
		"Here's the whole roster: positions, ages, contracts and each player's overall rating (OVR). " +
		"Want the full scouting report on someone? Click any player's name.";

	/// <summary>While the tour's first player card is open.</summary>
	public static string PlayerCardText =>
		"This is where you'll find a player's full detailed stats. Close the player details when you're ready.";

	/// <summary>Last roster tip, after the morale one: time to move on.</summary>
	public static string LeaveRosterText =>
		"Feel free to look around the roster as long as you like. Once you're finished, hit Back and we'll keep going.";

	public static string OpenStrategyText =>
		"Now for the fun part: the game plan. Click Game Strategy.";

	public static string RotationText =>
		"On the left is your team rotation: how many minutes each player gets. To start a game, you'll have to allocate " +
		"exactly 240 minutes between your players. You may be tempted to give your best players the maximum number of " +
		"minutes, but be careful. Players' injury risk increases the more time they play.";

	public static string AutoAssignText =>
		"A very useful tool on this page is... me! If you click the \"Auto-assign\" button, I'll set the rotation " +
		"as I see fit, so you don't have to worry about it.";

	public static string StrategiesText =>
		"On the right are your offensive and defensive strategies. The ★ marks the one that best fits your roster, " +
		"and the matchup line shows how it stacks up against your next opponent. Pick well and you'll steal a few points " +
		"every night. Pick badly and... I'll let you know.";

	public static string StrategyDoneText =>
		"That's everything you need for game night. Hit Back and let's get your first game going!";

	public static string PlayFirstGameText =>
		$"Click the Simulate Game button. Go get 'em, {CoachName}!";

	/// <summary>Shown the first time the user opens the in-season free agent list.</summary>
	public static string FreeAgencyText =>
		"This is the Free Agent list. These players are not currently on a team, and are mostly aging veterans or young " +
		"players who just missed a roster spot. These players can be useful when one of your players suffers a severe injury " +
		"or is just simply underperforming. One catch, you can only sign them for their asking contract, no negotiation. " +
		"Younger guys are usually cheap, but older, better veterans may look for more cash.";

	/// <summary>Shown the first time the user opens the Trades screen.</summary>
	public static string TradesText =>
		"Welcome to the trade market. You can shop one of your guys and see what other teams offer, or pick out a " +
		"player around the league and ask what it would take to get him. Teams value players mostly on overall and " +
		"age, and draft picks count too. Don't be surprised if they hang up on you when you ask about a star. " +
		"Keep an eye on the salary cap, since teams over it have to match salaries, and get your deals done before " +
		"the trade deadline in early February.";

	public static string WrapUpText =>
		"And that's your first game in the books! You know the basics now: check your roster, set your rotation " +
		"and strategy, and play. I'll pop in from time to time to explain new things as they come up. Good luck out there, " +
		$"{CoachName}!";
}
