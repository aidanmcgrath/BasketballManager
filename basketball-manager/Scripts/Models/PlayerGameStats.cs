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

	public PlayerGameStats(Player player)
	{
		Player = player;
	}
}
