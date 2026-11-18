/// <summary>One player's box score line for a single game.</summary>
public class PlayerGameStats
{
	public Player Player { get; }

	public int Minutes { get; set; }

	public int TwoPointersMade { get; set; }
	public int TwoPointersAttempted { get; set; }
	public int ThreePointersMade { get; set; }
	public int ThreePointersAttempted { get; set; }
	public int FreeThrowsMade { get; set; }
	public int FreeThrowsAttempted { get; set; }

	public int OffensiveRebounds { get; set; }
	public int DefensiveRebounds { get; set; }
	public int Assists { get; set; }
	public int Steals { get; set; }
	public int Blocks { get; set; }
	public int Turnovers { get; set; }

	public int FieldGoalsMade => TwoPointersMade + ThreePointersMade;
	public int FieldGoalsAttempted => TwoPointersAttempted + ThreePointersAttempted;
	public int Rebounds => OffensiveRebounds + DefensiveRebounds;
	public int Points => 2 * TwoPointersMade + 3 * ThreePointersMade + FreeThrowsMade;

	/// <summary>
	/// John Hollinger's Game Score: a one-number rating of a single-game performance
	/// (roughly: 10 is an average game, 20+ is great, 40 is legendary). Personal fouls aren't tracked.
	/// </summary>
	public double GameScore =>
		Points
		+ 0.4 * FieldGoalsMade
		- 0.7 * FieldGoalsAttempted
		- 0.4 * (FreeThrowsAttempted - FreeThrowsMade)
		+ 0.7 * OffensiveRebounds
		+ 0.3 * DefensiveRebounds
		+ Steals
		+ 0.7 * Assists
		+ 0.7 * Blocks
		- Turnovers;

	public PlayerGameStats(Player player)
	{
		Player = player;
	}
}
