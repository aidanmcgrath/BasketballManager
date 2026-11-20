using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>A player's career totals (regular season): seasons, games, minutes, points, rebounds and assists, plus awards won.</summary>
public class CareerStats
{
	public int Seasons { get; set; }
	public int GamesPlayed { get; set; }
	public int Minutes { get; set; }
	public int Points { get; set; }
	public int Rebounds { get; set; }
	public int Assists { get; set; }

	/// <summary>How many times he's won each award (only awards he's won are listed).</summary>
	public Dictionary<AwardType, int> Awards { get; set; } = new();

	public int AwardCount(AwardType type) => Awards.GetValueOrDefault(type);

	/// <summary>Records one more win of <paramref name="type"/>. Returns his total for that award.</summary>
	public int AddAward(AwardType type) => Awards[type] = AwardCount(type) + 1;

	/// <summary>e.g. "2x MVP  ·  1x DPOY", or "" if he's never won anything.</summary>
	public string AwardsText => AwardsSummary(Awards);

	/// <summary>e.g. "2x MVP  ·  1x DPOY" (in award order), or "".</summary>
	public static string AwardsSummary(IReadOnlyDictionary<AwardType, int> awards) =>
		string.Join("  ·  ", Enum.GetValues<AwardType>()
			.Where(t => awards.GetValueOrDefault(t) > 0)
			.Select(t => $"{awards[t]}x {t.ShortName()}"));

	public double PointsPerGame => PerGame(Points);
	public double ReboundsPerGame => PerGame(Rebounds);
	public double AssistsPerGame => PerGame(Assists);
	public double MinutesPerGame => PerGame(Minutes);

	private double PerGame(int total) => GamesPlayed == 0 ? 0 : (double)total / GamesPlayed;

	public CareerStats Copy()
	{
		var copy = (CareerStats)MemberwiseClone();
		copy.Awards = new Dictionary<AwardType, int>(Awards);
		return copy;
	}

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
	private static double MinutesPerGame(double overall) => Math.Clamp(-63.32 + 1.114 * overall, 6, 36);

	private static (double Points, double Rebounds, double Assists) Per36(Position position, double overall) => position switch
	{
		Position.PointGuard => (-41.16 + 0.727 * overall, 3.5, -6.22 + 0.170 * overall),
		Position.ShootingGuard => (-35.44 + 0.657 * overall, 4.2, -4.25 + 0.109 * overall),
		Position.SmallForward => (-45.23 + 0.780 * overall, 6.0, -4.21 + 0.099 * overall),
		Position.PowerForward => (-44.49 + 0.780 * overall, 9.1, -3.37 + 0.073 * overall),
		_ => (-31.97 + 0.605 * overall, 12.0, -2.71 + 0.060 * overall),
	};

	/// <summary>How far below (negative) a player's peak rating is expected to be at <paramref name="age"/>.</summary>
	private static double AgeAdjustment(int age) =>
		age < PeakStartAge ? -(PeakStartAge - age) * GrowthPerYear :
		age > PeakEndAge ? -(age - PeakEndAge) * DeclinePerYear : 0;

	/// <summary>Fills in <see cref="Player.CareerHistory"/> for each of the player's completed seasons.</summary>
	public static void Generate(Player player, Random random)
	{
		// Made-up seasons come with no awards: everyone's trophy case starts empty.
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
