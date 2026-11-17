using System;
using System.Collections.Generic;

/// <summary>
/// Rough, position-specific overall rating formula.
///
/// Overall = weighted average of the skill ratings (weights differ by position)
///         + a small height adjustment relative to the typical height for that position.
/// </summary>
public static class OverallCalculator
{
	/// <summary>Points added/removed per inch above/below the position's typical height.</summary>
	private const double HeightPointsPerInch = 0.5;

	/// <summary>The height adjustment never moves the overall more than this many points either way.</summary>
	private const double MaxHeightAdjustment = 3.0;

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

		double heightAdjustment = Math.Clamp(
			(heightInches - TypicalHeight[position]) * HeightPointsPerInch,
			-MaxHeightAdjustment,
			MaxHeightAdjustment);

		int overall = (int)Math.Round(skillScore + heightAdjustment);
		return Math.Clamp(overall, PlayerRatings.MinRating, PlayerRatings.MaxRating);
	}
}
