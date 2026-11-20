using System;
using System.Collections.Generic;

/// <summary>
/// Rough, position-specific overall rating formula.
///
/// Overall = weighted average of the skill ratings (weights differ by position)
///         + an elite bonus: points above 80 on any rating count extra (same weights)
///         + a small height adjustment relative to the typical height for that position.
/// </summary>
public static class OverallCalculator
{
	/// <summary>Points added/removed per inch above/below the position's typical height.</summary>
	private const double HeightPointsPerInch = 0.5;

	/// <summary>The height adjustment never moves the overall more than this many points either way.</summary>
	private const double MaxHeightAdjustment = 3.0;

	/// <summary>Ratings above this are elite: each point above it counts extra toward the overall.</summary>
	private const int EliteThreshold = 80;

	/// <summary>How much extra each elite point counts (0.75 = a 95 counts like 95 + 15 x 0.75).</summary>
	private const double EliteBonusRate = 0.75;

	/// <summary>Typical height (inches) for each position.</summary>
	private static readonly Dictionary<Position, int> TypicalHeight = new()
	{
		[Position.PointGuard] = 75,    // 6'3"
		[Position.ShootingGuard] = 77, // 6'5"
		[Position.SmallForward] = 79,  // 6'7"
		[Position.PowerForward] = 81,  // 6'9"
		[Position.Center] = 83,        // 6'11"
	};

	/// <summary>
	/// How much each rating matters at each position. Weights are relative,
	/// not percentages; they're normalized when the average is computed.
	/// Ratings left out of a position's table don't count toward it.
	/// </summary>
	private static readonly Dictionary<Position, Dictionary<RatingType, double>> Weights = new()
	{
		[Position.PointGuard] = new()
		{
			[RatingType.Passing] = 4.0,
			[RatingType.Speed] = 3.0,
			[RatingType.ThreePointShooting] = 3.0,
			[RatingType.OffensiveAwareness] = 3.0,
			[RatingType.PerimeterDefense] = 2.5,
			[RatingType.MidrangeShooting] = 2.0,
			[RatingType.DefensiveAwareness] = 2.0,
			[RatingType.FreeThrow] = 1.5,
			[RatingType.DrawFoul] = 1.5,
			[RatingType.CloseShooting] = 1.0,
			[RatingType.Dunking] = 0.5,
			[RatingType.Strength] = 0.5,
			[RatingType.InteriorDefense] = 0.5,
		},
		[Position.ShootingGuard] = new()
		{
			[RatingType.ThreePointShooting] = 4.0,
			[RatingType.MidrangeShooting] = 3.0,
			[RatingType.OffensiveAwareness] = 3.0,
			[RatingType.Speed] = 2.5,
			[RatingType.PerimeterDefense] = 2.5,
			[RatingType.Passing] = 2.0,
			[RatingType.DefensiveAwareness] = 2.0,
			[RatingType.CloseShooting] = 1.5,
			[RatingType.FreeThrow] = 1.5,
			[RatingType.DrawFoul] = 1.5,
			[RatingType.Dunking] = 1.0,
			[RatingType.Strength] = 1.0,
			[RatingType.InteriorDefense] = 0.5,
		},
		[Position.SmallForward] = new()
		{
			[RatingType.OffensiveAwareness] = 3.0,
			[RatingType.ThreePointShooting] = 2.5,
			[RatingType.MidrangeShooting] = 2.5,
			[RatingType.DefensiveAwareness] = 2.5,
			[RatingType.PerimeterDefense] = 2.5,
			[RatingType.Speed] = 2.0,
			[RatingType.CloseShooting] = 2.0,
			[RatingType.Passing] = 1.5,
			[RatingType.Dunking] = 1.5,
			[RatingType.Strength] = 1.5,
			[RatingType.InteriorDefense] = 1.5,
			[RatingType.DrawFoul] = 1.5,
			[RatingType.FreeThrow] = 1.0,
		},
		[Position.PowerForward] = new()
		{
			[RatingType.CloseShooting] = 3.0,
			[RatingType.Strength] = 3.0,
			[RatingType.InteriorDefense] = 3.0,
			[RatingType.OffensiveAwareness] = 2.5,
			[RatingType.DefensiveAwareness] = 2.5,
			[RatingType.MidrangeShooting] = 2.0,
			[RatingType.Dunking] = 2.0,
			[RatingType.ThreePointShooting] = 1.5,
			[RatingType.DrawFoul] = 1.5,
			[RatingType.Speed] = 1.0,
			[RatingType.Passing] = 1.0,
			[RatingType.PerimeterDefense] = 1.0,
			[RatingType.FreeThrow] = 1.0,
		},
		[Position.Center] = new()
		{
			[RatingType.CloseShooting] = 4.0,
			[RatingType.InteriorDefense] = 4.0,
			[RatingType.Strength] = 3.5,
			[RatingType.DefensiveAwareness] = 3.0,
			[RatingType.Dunking] = 2.5,
			[RatingType.OffensiveAwareness] = 2.5,
			[RatingType.DrawFoul] = 1.5,
			[RatingType.MidrangeShooting] = 1.0,
			[RatingType.Passing] = 1.0,
			[RatingType.Speed] = 0.5,
			[RatingType.ThreePointShooting] = 0.5,
			[RatingType.PerimeterDefense] = 0.5,
			[RatingType.FreeThrow] = 0.5,
		},
	};

	/// <summary>Typical height (inches) for a position.</summary>
	public static int TypicalHeightFor(Position position) => TypicalHeight[position];

	/// <summary>How much each rating counts toward the overall at a position.</summary>
	public static IReadOnlyDictionary<RatingType, double> GetWeights(Position position) => Weights[position];

	/// <summary>
	/// Moves a player's ratings so his overall lands exactly on <paramref name="target"/>: first all ratings
	/// shift together (keeping the player's shape), then single ratings are fine-tuned one point at a time
	/// (most important for the position first), since whole-point shifts can step right over the target.
	/// </summary>
	public static void AdjustToOverall(Player player, int target)
	{
		var types = Enum.GetValues<RatingType>();
		for (int pass = 0; pass < 10 && player.Overall != target; pass++)
		{
			// Elite ratings make one point of shift worth more than one point of overall, so shift by a
			// bit less than the miss (but at least one point) to avoid bouncing around the target.
			int miss = target - player.Overall;
			int shift = Math.Sign(miss) * Math.Max(1, (int)(Math.Abs(miss) * 0.7));
			foreach (var type in types)
				player.Ratings.Set(type, player.Ratings.Get(type) + shift);
		}

		var weights = Weights[player.Position];
		var byWeight = new List<RatingType>(types);
		byWeight.Sort((a, b) => weights.GetValueOrDefault(b, 0).CompareTo(weights.GetValueOrDefault(a, 0)));
		for (int step = 0; step < 200 && player.Overall != target; step++)
		{
			int direction = Math.Sign(target - player.Overall);
			var type = byWeight[step % byWeight.Count];
			player.Ratings.Set(type, player.Ratings.Get(type) + direction);
		}
	}

	public static int Calculate(Player player) =>
		Calculate(player.Ratings, player.HeightInches, player.Position);

	public static int Calculate(PlayerRatings ratings, int heightInches, Position position)
	{
		double weightedSum = 0;
		double totalWeight = 0;
		foreach (var (rating, weight) in Weights[position])
		{
			weightedSum += ratings.Get(rating) * weight;
			totalWeight += weight;
		}

		double skillScore = weightedSum / totalWeight;

		// Elite skills count extra: every point a rating sits above the elite line adds a bit more,
		// using the same position weights. A player who is great at a few important things (a shooter
		// like Curry, a passer like Jokić) rates highly without needing to be good at everything.
		double eliteSum = 0;
		foreach (var (rating, weight) in Weights[position])
			eliteSum += Math.Max(0, ratings.Get(rating) - EliteThreshold) * weight;
		skillScore += eliteSum / totalWeight * EliteBonusRate;

		double heightAdjustment = Math.Clamp(
			(heightInches - TypicalHeight[position]) * HeightPointsPerInch,
			-MaxHeightAdjustment,
			MaxHeightAdjustment);

		int overall = (int)Math.Round(skillScore + heightAdjustment);
		return Math.Clamp(overall, PlayerRatings.MinRating, PlayerRatings.MaxRating);
	}
}
