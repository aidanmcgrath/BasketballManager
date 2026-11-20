using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>How an offensive strategy changes the shape of a team's box score.</summary>
public class OffensiveStyle
{
	/// <summary>Change to the game's pace in points (applies to both teams: fast teams speed up the whole game).</summary>
	public double PaceChange { get; init; }

	/// <summary>Multiplier on how much this team's score swings game to game (higher = streakier).</summary>
	public double ScoreVariance { get; init; } = 1.0;

	/// <summary>Change to the average number of made threes / made free throws.</summary>
	public double ThreesMadeChange { get; init; }
	public double FreeThrowsMadeChange { get; init; }

	/// <summary>Change to the share of made shots that are assisted, and to turnovers per game.</summary>
	public double AssistRateChange { get; init; }
	public double TurnoversChange { get; init; }

	/// <summary>Change to the offensive rebound rate (share of own misses rebounded).</summary>
	public double OffensiveReboundRateChange { get; init; }

	/// <summary>Multiplier on a player's share of all shots (who the offense runs through).</summary>
	public Func<Player, double> Usage { get; init; } = _ => 1.0;

	/// <summary>Extra multipliers on who takes threes and twos (who gets which kind of shot).</summary>
	public Func<Player, double> ThreePointUsage { get; init; } = _ => 1.0;
	public Func<Player, double> TwoPointUsage { get; init; } = _ => 1.0;

	/// <summary>Multiplier on a player's share of assists.</summary>
	public Func<Player, double> AssistUsage { get; init; } = _ => 1.0;

	/// <summary>
	/// This offense as it plays against <paramref name="defense"/>: the defense's effects on the
	/// opponent (shot mix, turnovers, assists, rebounding, who gets shots) are layered on top.
	/// Pace is handled separately because both teams' choices affect it.
	/// </summary>
	public OffensiveStyle Against(DefensiveStyle defense) => new()
	{
		PaceChange = PaceChange,
		ScoreVariance = ScoreVariance * defense.OpponentScoreVariance,
		ThreesMadeChange = ThreesMadeChange + defense.OpponentThreesMadeChange,
		FreeThrowsMadeChange = FreeThrowsMadeChange + defense.OpponentFreeThrowsMadeChange,
		AssistRateChange = AssistRateChange + defense.OpponentAssistRateChange,
		TurnoversChange = TurnoversChange + defense.OpponentTurnoversChange,
		OffensiveReboundRateChange = OffensiveReboundRateChange + defense.OpponentOffensiveReboundRateChange,
		Usage = p => Usage(p) * defense.OpponentUsage(p),
		ThreePointUsage = ThreePointUsage,
		TwoPointUsage = TwoPointUsage,
		AssistUsage = AssistUsage,
	};
}

/// <summary>
/// Offensive strategies: how well a roster fits each one (worth points per game) and how
/// each one changes the way the team plays.
///
/// Fit compares the ratings a strategy relies on against the same players' overall offensive
/// ratings, so it rewards picking a strategy that matches what this particular roster is good at.
/// Balanced is always exactly neutral. A poor fit costs points.
/// </summary>
public static class OffensiveStrategies
{
	/// <summary>
	/// Points per game gained per rating point the roster is above average for the strategy.
	/// Rosters vary by about +/-1.5 rating points, so a typical team's best strategy is worth
	/// roughly +1.5 points per game and its worst roughly -1.5.
	/// </summary>
	private const double PointsPerFitRating = 0.8;

	/// <summary>Fit bonus/penalty is capped at this many points per game either way.</summary>
	private const double MaxFitPoints = 4.0;

	/// <summary>
	/// Typical (relevant - general) rating gap for each strategy across randomly generated rosters.
	/// Subtracting it means an average roster gets ~0 from every strategy, and only rosters
	/// that are unusually suited to a strategy gain from it. Calibrated by simulation.
	/// </summary>
	private static readonly Dictionary<OffensiveStrategy, double> TypicalFitGap = new()
	{
		[OffensiveStrategy.Motion] = 4.0,
		[OffensiveStrategy.Transition] = -1.5,
		[OffensiveStrategy.Perimeter] = 4.05,
		[OffensiveStrategy.Post] = 4.85,
	};

	// Run Through Star: compares the best player's overall with the team's overall.
	// A typical team's best player is ~6.5 overall above the team; each point beyond that is worth 0.5 pts/game.
	private const double TypicalStarGap = 6.45;
	private const double PointsPerStarGap = 0.5;

	/// <summary>How much more the star shoots / creates under Run Through Star.</summary>
	private const double StarUsageMultiplier = 1.35;
	private const double StarAssistMultiplier = 1.15;

	/// <summary>Ratings are scaled relative to this when they shift who takes shots.</summary>
	private const double RatingBaseline = 75.0;

	private static double Scaled(int rating, double power) => Math.Pow(rating / RatingBaseline, power);

	private static bool IsGuardOrWing(Player p) =>
		p.Position is Position.PointGuard or Position.ShootingGuard or Position.SmallForward;

	private static bool IsBig(Player p) => p.Position is Position.PowerForward or Position.Center;

	/// <summary>Average of a player's offense-related ratings; the baseline that fit is measured against.</summary>
	private static double GeneralOffense(Player p)
	{
		var r = p.Ratings;
		return (r.Speed + r.ThreePointShooting + r.MidrangeShooting + r.CloseShooting + r.Passing
			+ r.Dunking + r.OffensiveAwareness + r.FreeThrow + r.DrawFoul) / 9.0;
	}

	/// <summary>The ratings each strategy relies on, and how much each position matters to it.</summary>
	private static (Func<Player, double> Relevant, Func<Player, double> PositionWeight)? FitDefinition(OffensiveStrategy strategy) =>
		strategy switch
		{
			OffensiveStrategy.Motion => (
				p => (p.Ratings.Passing + p.Ratings.OffensiveAwareness) / 2.0,
				p => p.Position == Position.PointGuard ? 2.0 : 1.0),
			OffensiveStrategy.Transition => (
				p => (2.0 * p.Ratings.Speed + p.Ratings.Dunking) / 3.0,
				_ => 1.0),
			OffensiveStrategy.Perimeter => (
				p => (2.0 * p.Ratings.ThreePointShooting + p.Ratings.MidrangeShooting) / 3.0,
				p => IsGuardOrWing(p) ? 1.5 : 0.5),
			OffensiveStrategy.Post => (
				p => (2.0 * p.Ratings.CloseShooting + p.Ratings.Dunking + p.Ratings.Strength) / 4.0,
				p => IsBig(p) ? 1.5 : 0.5),
			_ => null,
		};

	/// <summary>
	/// Points per game this strategy adds (or costs) for a team given who's playing and for how long.
	/// Balanced is always 0.
	/// </summary>
	public static double FitPoints(OffensiveStrategy strategy, IReadOnlyDictionary<Player, int> gameMinutes)
	{
		var active = gameMinutes.Where(kv => kv.Value > 0).ToList();
		if (active.Count == 0 || strategy == OffensiveStrategy.Balanced)
			return 0;

		if (strategy == OffensiveStrategy.RunThroughStar)
		{
			double teamOverall = active.Sum(kv => kv.Key.Overall * (double)kv.Value) / active.Sum(kv => kv.Value);
			int starOverall = active.Max(kv => kv.Key.Overall);
			double starGap = starOverall - teamOverall;
			return Math.Clamp((starGap - TypicalStarGap) * PointsPerStarGap, -MaxFitPoints, MaxFitPoints);
		}

		var (relevant, positionWeight) = FitDefinition(strategy)!.Value;
		double totalWeight = active.Sum(kv => kv.Value * positionWeight(kv.Key));
		double relevantAverage = active.Sum(kv => kv.Value * positionWeight(kv.Key) * relevant(kv.Key)) / totalWeight;
		double generalAverage = active.Sum(kv => kv.Value * positionWeight(kv.Key) * GeneralOffense(kv.Key)) / totalWeight;

		double gap = relevantAverage - generalAverage - TypicalFitGap[strategy];
		return Math.Clamp(gap * PointsPerFitRating, -MaxFitPoints, MaxFitPoints);
	}

	/// <summary>The strategy with the best fit for this roster on <paramref name="date"/>.</summary>
	public static OffensiveStrategy BestFit(Team team, DateOnly date)
	{
		var minutes = Lineup.GetGameMinutes(team, date);
		return Enum.GetValues<OffensiveStrategy>()
			.OrderByDescending(s => FitPoints(s, minutes))
			.First();
	}

	/// <summary>How the strategy changes the team's box score.</summary>
	public static OffensiveStyle StyleFor(OffensiveStrategy strategy, IReadOnlyDictionary<Player, int> gameMinutes)
	{
		switch (strategy)
		{
			case OffensiveStrategy.Motion:
				return new OffensiveStyle
				{
					AssistRateChange = 0.07,
					TurnoversChange = -1.0,
					Usage = p => Scaled(p.Ratings.OffensiveAwareness, 1.5),
					AssistUsage = p => (p.Position == Position.PointGuard ? 1.4 : 1.0) * Scaled(p.Ratings.Passing, 2.0),
				};

			case OffensiveStrategy.Transition:
				return new OffensiveStyle
				{
					PaceChange = 4.0,
					FreeThrowsMadeChange = 1.0,
					TurnoversChange = 1.5,
					Usage = p => Scaled(p.Ratings.Speed, 2.0),
					TwoPointUsage = p => Scaled(p.Ratings.Dunking, 1.5),
				};

			case OffensiveStrategy.Perimeter:
				return new OffensiveStyle
				{
					ScoreVariance = 1.15,
					ThreesMadeChange = 3.5,
					FreeThrowsMadeChange = -1.0,
					Usage = p => IsGuardOrWing(p) ? 1.25 : 0.8,
					ThreePointUsage = p => Scaled(p.Ratings.ThreePointShooting, 2.0),
				};

			case OffensiveStrategy.Post:
				return new OffensiveStyle
				{
					PaceChange = -2.0,
					ScoreVariance = 0.9,
					ThreesMadeChange = -3.5,
					FreeThrowsMadeChange = 2.5,
					OffensiveReboundRateChange = 0.03,
					Usage = p => IsBig(p) ? 1.4 : 0.85,
					TwoPointUsage = p => Scaled(p.Ratings.CloseShooting, 2.0),
				};

			case OffensiveStrategy.RunThroughStar:
			{
				var star = gameMinutes.Where(kv => kv.Value > 0)
					.OrderByDescending(kv => kv.Key.Overall)
					.Select(kv => kv.Key)
					.FirstOrDefault();
				return new OffensiveStyle
				{
					Usage = p => p == star ? StarUsageMultiplier : 1.0,
					AssistUsage = p => p == star ? StarAssistMultiplier : 1.0,
				};
			}

			default:
				return new OffensiveStyle();
		}
	}
}
