using System;

/// <summary>A player's career totals (regular season): seasons, games, minutes, points, rebounds and assists.</summary>
public class CareerStats
{
	public int Seasons { get; set; }
	public int GamesPlayed { get; set; }
	public int Minutes { get; set; }
	public int Points { get; set; }
	public int Rebounds { get; set; }
	public int Assists { get; set; }

	public double PointsPerGame => PerGame(Points);
	public double ReboundsPerGame => PerGame(Rebounds);
	public double AssistsPerGame => PerGame(Assists);
	public double MinutesPerGame => PerGame(Minutes);

	private double PerGame(int total) => GamesPlayed == 0 ? 0 : (double)total / GamesPlayed;

	public CareerStats Copy() => (CareerStats)MemberwiseClone();

	/// <summary>Adds one season (counts as a season even if they didn't play).</summary>
	public void AddSeason(PlayerSeasonStats? season)
	{
		Seasons++;
		if (season is null)
			return;
		GamesPlayed += season.GamesPlayed;
		Minutes += season.Minutes;
		Points += season.Points;
		Rebounds += season.Rebounds;
		Assists += season.Assists;
	}

	/// <summary>The player's career through the current season: completed seasons plus this one so far.</summary>
	public static CareerStats Through(Player player, Season season)
	{
		var career = player.CareerHistory.Copy();
		career.AddSeason(season.StatsFor(player));
		return career;
	}
}

/// <summary>
/// Players created for a new league already have years in the league, but no record of them.
/// This makes up a believable history for those seasons, based on how good the player probably was
/// at each age and how the game simulation turns a rating into minutes and stats.
/// </summary>
public static class CareerHistoryGenerator
{
	/// <summary>Players improve until this age...</summary>
	private const int PeakStartAge = 27;

	/// <summary>...hold steady until this age, then decline.</summary>
	private const int PeakEndAge = 30;

	private const double GrowthPerYear = 2.0;
	private const double DeclinePerYear = 1.5;

	private const double AverageGames = 68;
	private const double GamesStdDev = 10;

	// Production fits measured from simulated seasons (per 36 minutes, by overall rating and position).
	private static double MinutesPerGame(double overall) => Math.Clamp(-60.6 + 1.081 * overall, 6, 36);

	private static (double Points, double Rebounds, double Assists) Per36(Position position, double overall) => position switch
	{
		Position.PointGuard => (-71.95 + 1.126 * overall, 3.5, -12.93 + 0.263 * overall),
		Position.ShootingGuard => (-84.70 + 1.307 * overall, 4.3, -6.94 + 0.142 * overall),
		Position.SmallForward => (-82.00 + 1.259 * overall, 6.1, -6.00 + 0.120 * overall),
		Position.PowerForward => (-59.69 + 0.946 * overall, 9.3, -3.84 + 0.077 * overall),
		_ => (-77.60 + 1.169 * overall, 12.1, -5.00 + 0.087 * overall),
	};

	/// <summary>How far below (negative) a player's peak rating is expected to be at <paramref name="age"/>.</summary>
	private static double AgeAdjustment(int age) =>
		age < PeakStartAge ? -(PeakStartAge - age) * GrowthPerYear :
		age > PeakEndAge ? -(age - PeakEndAge) * DeclinePerYear : 0;

	/// <summary>Fills in <see cref="Player.CareerHistory"/> for each of the player's completed seasons.</summary>
	public static void Generate(Player player, Random random)
	{
		var career = new CareerStats();
		double peak = player.Overall - AgeAdjustment(player.Age);

		for (int yearsAgo = player.YearsOfExperience; yearsAgo >= 1; yearsAgo--)
		{
			double overall = Math.Clamp(peak + AgeAdjustment(player.Age - yearsAgo) + random.NextGaussian(0, 1.5), 50, 99);
			int games = (int)Math.Clamp(Math.Round(random.NextGaussian(AverageGames, GamesStdDev)), 10, 82);
			double minutes = MinutesPerGame(overall) * games;
			var (points, rebounds, assists) = Per36(player.Position, overall);

			career.Seasons++;
			career.GamesPlayed += games;
			career.Minutes += (int)Math.Round(minutes);
			career.Points += (int)Math.Round(Math.Max(2, points) * minutes / 36);
			career.Rebounds += (int)Math.Round(rebounds * minutes / 36);
			career.Assists += (int)Math.Round(Math.Max(0.5, assists) * minutes / 36);
		}

		player.CareerHistory = career;
	}
}
