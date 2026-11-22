using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>How a defensive strategy changes the game: mostly applied to the opponent's offense.</summary>
public class DefensiveStyle
{
	/// <summary>Change to the game's pace in points (applies to both teams).</summary>
	public double PaceChange { get; init; }

	/// <summary>Multiplier on how much the opponent's score swings game to game.</summary>
	public double OpponentScoreVariance { get; init; } = 1.0;

	/// <summary>Changes to the opponent's made threes / made free throws / turnovers / assist rate / offensive rebound rate.</summary>
	public double OpponentThreesMadeChange { get; init; }
	public double OpponentFreeThrowsMadeChange { get; init; }
	public double OpponentTurnoversChange { get; init; }
	public double OpponentAssistRateChange { get; init; }
	public double OpponentOffensiveReboundRateChange { get; init; }

	/// <summary>Multiplier on an opposing player's share of shots (e.g. Box-and-One limits their star).</summary>
	public Func<Player, double> OpponentUsage { get; init; } = _ => 1.0;

	/// <summary>Change to the share of opponent turnovers that are this team's steals, and to blocks per game.</summary>
	public double StealShareChange { get; init; }
	public double BlocksChange { get; init; }

	/// <summary>Multiplier on this team's own players' injury chance.</summary>
	public double InjuryRiskMultiplier { get; init; } = 1.0;
}

/// <summary>
/// Defensive strategies. A defense's value in a game (points per game in your favor) is:
///   roster fit  - how well your defenders suit it (centered so an average roster gets ~0)
/// + matchup     - how it fares against the opponent's offensive strategy (and, for Box-and-One, their star)
/// Man-to-Man is always exactly neutral.
/// </summary>
public static class DefensiveStrategies
{
	// --- Roster fit (same approach as offense) ---

	/// <summary>
	/// Points per game per rating point the roster is above average for the defense. Rosters vary by
	/// ~1.4 rating points, so a typical team's best-fitting defense is worth about +1 point per game.
	/// </summary>
	private const double PointsPerFitRating = 0.6;

	/// <summary>Box-and-One compares one stopper against the team, which varies ~3x more, so it's scaled down.</summary>
	private const double BoxAndOnePointsPerFitRating = 0.2;

	private const double MaxFitPoints = 3.0;

	/// <summary>Typical (relevant - general) rating gap across random rosters. Calibrated by simulation.</summary>
	private static readonly Dictionary<DefensiveStrategy, double> TypicalFitGap = new()
	{
		[DefensiveStrategy.Zone23] = 1.0,
		[DefensiveStrategy.Zone32] = 0.3,
		[DefensiveStrategy.Zone131] = 1.7,
		[DefensiveStrategy.BoxAndOne] = 11.0,
		[DefensiveStrategy.Press] = 0.3,
	};

	/// <summary>Box-and-One's stopper must play at least this many minutes to count.</summary>
	private const int StopperMinMinutes = 20;

	// --- Matchups ---

	/// <summary>
	/// Points per game in the defense's favor against each offense (positive = defense wins the matchup).
	/// Columns: Balanced, Motion, Transition, Perimeter, Post, Run Through Star.
	/// </summary>
	private static readonly Dictionary<DefensiveStrategy, double[]> MatchupTable = new()
	{
		[DefensiveStrategy.ManToMan] = new[] { 0.0, 0.0, 0.0, 0.0, 0.0, 0.0 },
		[DefensiveStrategy.Zone23] = new[] { 0.0, -0.5, -0.5, -2.0, 2.0, 0.0 },
		[DefensiveStrategy.Zone32] = new[] { 0.0, -0.5, 0.0, 2.0, -2.0, 0.0 },
		[DefensiveStrategy.Zone131] = new[] { 0.0, 2.0, -1.0, 0.0, -1.5, 0.5 },
		[DefensiveStrategy.BoxAndOne] = new[] { -0.5, -1.5, -0.5, -0.5, -0.5, 2.5 },
		[DefensiveStrategy.Press] = new[] { 0.0, 0.5, -2.0, 0.0, 1.5, 0.0 },
	};

	/// <summary>
	/// Box-and-One also gains (or loses) value with how dominant the opponent's best player is:
	/// per overall point their star is above a typical team's star gap (~6.5 over the team).
	/// </summary>
	private const double TypicalStarGap = 6.45;
	private const double BoxAndOnePointsPerStarGap = 0.3;
	private const double MaxBoxAndOneStarPoints = 2.0;

	/// <summary>How much Box-and-One cuts the opposing star's share of shots.</summary>
	private const double BoxAndOneStarUsage = 0.65;

	private const double PressInjuryRiskMultiplier = 1.25;

	private static bool IsGuardOrWing(Player p) =>
		p.Position is Position.PointGuard or Position.ShootingGuard or Position.SmallForward;

	private static bool IsBig(Player p) => p.Position is Position.PowerForward or Position.Center;

	/// <summary>Average of a player's defense-related ratings; the baseline fit is measured against.</summary>
	private static double GeneralDefense(Player p)
	{
		var r = p.Ratings;
		return (r.DefensiveAwareness + r.PerimeterDefense + r.InteriorDefense + r.Strength + r.Speed) / 5.0;
	}

	private static double StopperRating(Player p) => (p.Ratings.PerimeterDefense + p.Ratings.DefensiveAwareness) / 2.0;

	private static (Func<Player, double> Relevant, Func<Player, double> PositionWeight)? FitDefinition(DefensiveStrategy strategy) =>
		strategy switch
		{
			DefensiveStrategy.Zone23 => (
				p => (2.0 * p.Ratings.InteriorDefense + p.Ratings.Strength) / 3.0,
				p => IsBig(p) ? 1.5 : 1.0),
			DefensiveStrategy.Zone32 => (
				p => (2.0 * p.Ratings.PerimeterDefense + p.Ratings.Speed) / 3.0,
				p => IsGuardOrWing(p) ? 1.5 : 1.0),
			DefensiveStrategy.Zone131 => (
				p => (2.0 * p.Ratings.DefensiveAwareness + p.Ratings.PerimeterDefense) / 3.0,
				_ => 1.0),
			DefensiveStrategy.Press => (
				p => (2.0 * p.Ratings.Speed + p.Ratings.DefensiveAwareness) / 3.0,
				_ => 1.0),
			_ => null,
		};

	/// <summary>Points per game this defense is worth for a team given its own players (ignores the opponent).</summary>
	public static double FitPoints(DefensiveStrategy strategy, IReadOnlyDictionary<Player, int> gameMinutes)
	{
		var active = gameMinutes.Where(kv => kv.Value > 0).ToList();
		if (active.Count == 0 || strategy == DefensiveStrategy.ManToMan)
			return 0;

		double totalMinutes = active.Sum(kv => kv.Value);
		double gap;

		if (strategy == DefensiveStrategy.BoxAndOne)
		{
			// How much better your best perimeter stopper is than your team's general defense.
			var stoppers = active.Where(kv => kv.Value >= StopperMinMinutes).Select(kv => kv.Key).ToList();
			if (stoppers.Count == 0)
				stoppers = active.Select(kv => kv.Key).ToList();
			double best = stoppers.Max(StopperRating);
			double teamGeneral = active.Sum(kv => kv.Value * GeneralDefense(kv.Key)) / totalMinutes;
			gap = best - teamGeneral;
		}
		else
		{
			var (relevant, positionWeight) = FitDefinition(strategy)!.Value;
			double totalWeight = active.Sum(kv => kv.Value * positionWeight(kv.Key));
			double relevantAverage = active.Sum(kv => kv.Value * positionWeight(kv.Key) * relevant(kv.Key)) / totalWeight;
			double generalAverage = active.Sum(kv => kv.Value * positionWeight(kv.Key) * GeneralDefense(kv.Key)) / totalWeight;
			gap = relevantAverage - generalAverage;
		}

		double pointsPerRating = strategy == DefensiveStrategy.BoxAndOne ? BoxAndOnePointsPerFitRating : PointsPerFitRating;
		return Math.Clamp((gap - TypicalFitGap[strategy]) * pointsPerRating, -MaxFitPoints, MaxFitPoints);
	}

	/// <summary>
	/// Points per game this defense is worth against a specific opponent: their offensive strategy,
	/// plus (for Box-and-One) how dominant their best player is.
	/// </summary>
	public static double MatchupPoints(
		DefensiveStrategy defense, OffensiveStrategy opponentOffense, IReadOnlyDictionary<Player, int> opponentMinutes)
	{
		double points = MatchupTable[defense][(int)opponentOffense];

		if (defense == DefensiveStrategy.BoxAndOne)
		{
			var active = opponentMinutes.Where(kv => kv.Value > 0).ToList();
			if (active.Count > 0)
			{
				double teamOverall = active.Sum(kv => kv.Key.Overall * (double)kv.Value) / active.Sum(kv => kv.Value);
				double starGap = active.Max(kv => kv.Key.Overall) - teamOverall;
				points += Math.Clamp((starGap - TypicalStarGap) * BoxAndOnePointsPerStarGap,
					-MaxBoxAndOneStarPoints, MaxBoxAndOneStarPoints);
			}
		}

		return points;
	}

	/// <summary>
	/// Points per game knocked off Press when recommending a defense, for its extra injury risk. Press is only
	/// the pick when its fit beats the next best by more than this.
	/// </summary>
	public const double PressRecommendationPenalty = 0.5;

	/// <summary>
	/// How good a defense is as a recommendation: its roster fit, less <see cref="PressRecommendationPenalty"/>
	/// for Press. Used for the ★ and AI teams' choices (the fit shown to the user is unchanged).
	/// </summary>
	public static double RecommendationScore(DefensiveStrategy strategy, double fitPoints) =>
		strategy == DefensiveStrategy.Press ? fitPoints - PressRecommendationPenalty : fitPoints;

	/// <summary>
	/// The recommended defense for this team on <paramref name="date"/>: best roster fit, with Press's
	/// injury penalty (ignores opponents).
	/// </summary>
	public static DefensiveStrategy BestFit(Team team, DateOnly date)
	{
		var minutes = Lineup.GetGameMinutes(team, date);
		return Enum.GetValues<DefensiveStrategy>()
			.OrderByDescending(s => RecommendationScore(s, FitPoints(s, minutes)))
			.First();
	}

	public static double InjuryRiskMultiplier(DefensiveStrategy strategy) =>
		strategy == DefensiveStrategy.Press ? PressInjuryRiskMultiplier : 1.0;

	/// <summary>How the defense changes the game, given who the opponent is playing.</summary>
	public static DefensiveStyle StyleFor(DefensiveStrategy strategy, IReadOnlyDictionary<Player, int> opponentMinutes)
	{
		switch (strategy)
		{
			case DefensiveStrategy.Zone23:
				return new DefensiveStyle
				{
					OpponentThreesMadeChange = 2.0,
					OpponentFreeThrowsMadeChange = -1.0,
					OpponentOffensiveReboundRateChange = 0.02, // zones are harder to box out from
					BlocksChange = 1.5,
				};

			case DefensiveStrategy.Zone32:
				return new DefensiveStyle
				{
					OpponentThreesMadeChange = -2.0,
					OpponentFreeThrowsMadeChange = 1.0,
					BlocksChange = -0.5,
				};

			case DefensiveStrategy.Zone131:
				return new DefensiveStyle
				{
					OpponentThreesMadeChange = 1.0, // corners are left open
					OpponentTurnoversChange = 2.0,
					OpponentAssistRateChange = -0.04,
					StealShareChange = 0.06,
				};

			case DefensiveStrategy.BoxAndOne:
			{
				var star = opponentMinutes.Where(kv => kv.Value > 0)
					.OrderByDescending(kv => kv.Key.Overall)
					.Select(kv => kv.Key)
					.FirstOrDefault();
				return new DefensiveStyle
				{
					OpponentUsage = p => p == star ? BoxAndOneStarUsage : 1.0,
				};
			}

			case DefensiveStrategy.Press:
				return new DefensiveStyle
				{
					PaceChange = 2.5,
					OpponentScoreVariance = 1.1,
					OpponentTurnoversChange = 3.0,
					StealShareChange = 0.08,
					InjuryRiskMultiplier = PressInjuryRiskMultiplier,
				};

			default:
				return new DefensiveStyle();
		}
	}
}
