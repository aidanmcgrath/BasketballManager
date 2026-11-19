using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Offseason player development: every player ages a year and their ratings move.
///
/// Each player gets a target overall change from their age (during the season that just ended): young
/// players improve the most (about +2.5 to +3 at 19-20, tapering to about 0 at 27), and from about 28 players
/// decline, faster every year. Random variation on top keeps it interesting (more for young players),
/// and gains shrink for players already near the top of the scale.
///
/// The change is spread over the individual ratings: when declining, athletic ratings (speed, dunking,
/// perimeter defense) drop the most while skills and awareness hold up; when improving, skills and
/// awareness grow a bit more. Each rating also gets its own noise, then all ratings are nudged together
/// so the overall lands on the target.
/// </summary>
public static class ProgressionSimulator
{
	/// <summary>How strongly each rating follows the player's change (when declining, when improving).</summary>
	private static readonly Dictionary<RatingType, (double Decline, double Growth)> RatingFactors = new()
	{
		[RatingType.Speed] = (1.7, 0.8),
		[RatingType.ThreePointShooting] = (0.5, 1.2),
		[RatingType.MidrangeShooting] = (0.5, 1.1),
		[RatingType.CloseShooting] = (0.9, 1.0),
		[RatingType.Passing] = (0.5, 1.1),
		[RatingType.Dunking] = (1.6, 0.9),
		[RatingType.OffensiveAwareness] = (0.3, 1.3),
		[RatingType.DefensiveAwareness] = (0.5, 1.2),
		[RatingType.Strength] = (0.8, 1.0),
		[RatingType.PerimeterDefense] = (1.4, 1.0),
		[RatingType.InteriorDefense] = (1.0, 1.0),
		[RatingType.FreeThrow] = (0.3, 1.0),
		[RatingType.DrawFoul] = (1.0, 0.9),
	};

	/// <summary>Random variation per rating, on top of the player's overall change.</summary>
	private const double RatingNoise = 1.5;

	/// <summary>Expected overall change for a player who was this age during the season.</summary>
	public static double ExpectedChange(int age) => age switch
	{
		<= 19 => 2.9,
		20 => 2.6,
		21 => 2.3,
		22 => 1.9,
		23 => 1.5,
		24 => 1.1,
		25 => 0.6,
		26 => 0.2,
		27 => -0.1,
		28 => -0.4,
		29 => -0.8,
		30 => -1.3,
		31 => -1.9,
		32 => -2.5,
		33 => -3.2,
		34 => -3.9,
		35 => -4.6,
		_ => -4.6 - 0.7 * (age - 35),
	};

	/// <summary>How unpredictable a player's development is (standard deviation, OVR points).</summary>
	private static double Variance(int age) => age <= 24 ? 2.2 : age <= 30 ? 1.6 : 1.8;

	/// <summary>
	/// Ages every player in the league by a year and develops their ratings. Returns a before-snapshot
	/// of the user's players (for the progression screen).
	/// </summary>
	/// <param name="rookies">Players drafted (or undrafted prospects) this offseason: they still have no NBA experience.</param>
	public static List<PlayerProgression> Run(League league, Team userTeam, ISet<Player> rookies, Random random)
	{
		var snapshots = userTeam.Roster
			.Select(p => new PlayerProgression(p, p.Age, p.Overall, Enum.GetValues<RatingType>().Select(p.Ratings.Get).ToArray()))
			.ToList();

		foreach (var player in league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).Distinct().ToList())
		{
			Develop(player, random);
			player.Age++;
			if (!rookies.Contains(player))
				player.YearsOfExperience++;
		}
		return snapshots;
	}

	private static void Develop(Player player, Random random)
	{
		int overall = player.Overall;
		double change = ExpectedChange(player.Age) + random.NextGaussian(0, Variance(player.Age));

		// Gains get harder near the top: full gains up to 72 OVR, shrinking to 25% at 99.
		if (change > 0 && overall > 72)
			change *= Math.Max(0.25, 1 - (overall - 72) / 27.0 * 0.75);
		int target = Math.Clamp(overall + (int)Math.Round(change), 40, 99);
		int targetChange = target - overall;

		// Spread the change across ratings, with their own noise.
		var types = Enum.GetValues<RatingType>();
		var raw = types.ToDictionary(t => t, t =>
		{
			var (decline, growth) = RatingFactors[t];
			double factor = targetChange < 0 ? decline : growth;
			return player.Ratings.Get(t) + targetChange * factor + random.NextGaussian(0, RatingNoise);
		});
		foreach (var type in types)
			player.Ratings.Set(type, (int)Math.Round(raw[type]));

		// Nudge everything together so the overall lands on the target (a couple of passes handles rounding).
		for (int pass = 0; pass < 3 && player.Overall != target; pass++)
		{
			int miss = target - player.Overall;
			foreach (var type in types)
				player.Ratings.Set(type, player.Ratings.Get(type) + miss);
		}
	}
}
