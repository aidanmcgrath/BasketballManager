/// <summary>A player's running stat totals for one season, plus per-game averages.</summary>
public class PlayerSeasonStats
{
	public Player Player { get; }

	public int GamesPlayed { get; private set; }
	public int Minutes { get; private set; }

	public int TwoPointersMade { get; private set; }
	public int TwoPointersAttempted { get; private set; }
	public int ThreePointersMade { get; private set; }
	public int ThreePointersAttempted { get; private set; }
	public int FreeThrowsMade { get; private set; }
	public int FreeThrowsAttempted { get; private set; }

	public int OffensiveRebounds { get; private set; }
	public int DefensiveRebounds { get; private set; }
	public int Assists { get; private set; }
	public int Steals { get; private set; }
	public int Blocks { get; private set; }
	public int Turnovers { get; private set; }

	public PlayerSeasonStats(Player player)
	{
		Player = player;
	}

	// --- Totals ---
	public int Points => 2 * TwoPointersMade + 3 * ThreePointersMade + FreeThrowsMade;
	public int Rebounds => OffensiveRebounds + DefensiveRebounds;
	public int FieldGoalsMade => TwoPointersMade + ThreePointersMade;
	public int FieldGoalsAttempted => TwoPointersAttempted + ThreePointersAttempted;

	// --- Per-game averages (0 if the player hasn't played) ---
	public double PointsPerGame => PerGame(Points);
	public double ReboundsPerGame => PerGame(Rebounds);
	public double AssistsPerGame => PerGame(Assists);
	public double StealsPerGame => PerGame(Steals);
	public double BlocksPerGame => PerGame(Blocks);
	public double TurnoversPerGame => PerGame(Turnovers);
	public double MinutesPerGame => PerGame(Minutes);

	// --- Shooting percentages (0-1; 0 if no attempts) ---
	public double FieldGoalPct => Pct(FieldGoalsMade, FieldGoalsAttempted);
	public double ThreePointPct => Pct(ThreePointersMade, ThreePointersAttempted);
	public double FreeThrowPct => Pct(FreeThrowsMade, FreeThrowsAttempted);

	/// <summary>Adds one game's box score line to the season totals.</summary>
	public void Add(PlayerGameStats game)
	{
		GamesPlayed++;
		Minutes += game.Minutes;
		TwoPointersMade += game.TwoPointersMade;
		TwoPointersAttempted += game.TwoPointersAttempted;
		ThreePointersMade += game.ThreePointersMade;
		ThreePointersAttempted += game.ThreePointersAttempted;
		FreeThrowsMade += game.FreeThrowsMade;
		FreeThrowsAttempted += game.FreeThrowsAttempted;
		OffensiveRebounds += game.OffensiveRebounds;
		DefensiveRebounds += game.DefensiveRebounds;
		Assists += game.Assists;
		Steals += game.Steals;
		Blocks += game.Blocks;
		Turnovers += game.Turnovers;
	}

	private double PerGame(int total) => GamesPlayed == 0 ? 0 : (double)total / GamesPlayed;

	private static double Pct(int made, int attempted) => attempted == 0 ? 0 : (double)made / attempted;
}
