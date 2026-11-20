/// <summary>
/// Coach Johnson's first-game tour, in order. Each step says what the user should do next; the screens
/// involved show his tip for the current step and move the tour along when the user does it.
/// </summary>
public enum TutorialStep
{
	/// <summary>Hub: click View Roster.</summary>
	OpenRoster,

	/// <summary>Roster: click a player's name to open his full ratings.</summary>
	ViewPlayer,

	/// <summary>Roster: (player card seen) head back to the hub.</summary>
	LeaveRoster,

	/// <summary>Hub: click Game Strategy.</summary>
	OpenStrategy,

	/// <summary>Game Strategy: how the rotation works.</summary>
	Rotation,

	/// <summary>Game Strategy: how offensive and defensive strategies work.</summary>
	Strategies,

	/// <summary>Back on the hub: simulate the first game.</summary>
	PlayFirstGame,

	/// <summary>First game played: "you know the basics now".</summary>
	WrapUp,

	Done,
}
