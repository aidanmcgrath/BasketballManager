using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Rolls for injuries after a game. The more minutes a player logs, the more likely they get hurt,
/// with the risk climbing steeply past 40 minutes to discourage running starters into the ground.
/// </summary>
public static class InjurySimulator
{
	/// <summary>
	/// Injury chance per game at a given number of minutes played (including overtime).
	/// Values between points are blended linearly, so one extra minute never causes a big jump.
	///
	///   ~5 min: 0.25%   ~15 min: 0.5%   ~25 min: 1%   ~35 min: 1.75%   ~42 min: 4%   48+ min: 7.5%
	/// </summary>
	private static readonly (int Minutes, double Chance)[] RiskCurve =
	{
		(0, 0.0000),
		(1, 0.0020),
		(5, 0.0025),
		(15, 0.0050),
		(25, 0.0100),
		(35, 0.0175),
		(42, 0.0400),
		(48, 0.0750),
	};

	/// <summary>Chance (0-1) that a player who played <paramref name="minutes"/> gets injured in that game.</summary>
	public static double InjuryChance(int minutes)
	{
		if (minutes <= RiskCurve[0].Minutes)
			return RiskCurve[0].Chance;
		if (minutes >= RiskCurve[^1].Minutes)
			return RiskCurve[^1].Chance;

		for (int i = 1; i < RiskCurve.Length; i++)
		{
			var (upperMinutes, upperChance) = RiskCurve[i];
			if (minutes <= upperMinutes)
			{
				var (lowerMinutes, lowerChance) = RiskCurve[i - 1];
				double t = (minutes - lowerMinutes) / (double)(upperMinutes - lowerMinutes);
				return lowerChance + t * (upperChance - lowerChance);
			}
		}
		return RiskCurve[^1].Chance;
	}

	/// <summary>
	/// Rolls an injury check for everyone who played in <paramref name="game"/>
	/// (risk scaled up for teams playing a high-intensity defense like the press).
	/// Injured players get an <see cref="Injury"/> that keeps them out until its return date.
	/// </summary>
	/// <returns>Injuries suffered in this game (usually none).</returns>
	public static List<Injury> RollInjuries(Game game, Random random)
	{
		var injuries = new List<Injury>();

		// Some defensive strategies (the press) wear players down and raise their injury risk;
		// the user's Medic perk lowers it.
		double homeRisk = DefensiveStrategies.InjuryRiskMultiplier(game.HomeTeam.DefensiveStrategy)
			* CoachPerks.InjuryRiskMultiplier(game.HomeTeam.HeadCoach);
		double awayRisk = DefensiveStrategies.InjuryRiskMultiplier(game.AwayTeam.DefensiveStrategy)
			* CoachPerks.InjuryRiskMultiplier(game.AwayTeam.HeadCoach);
		var lines = (game.HomeStats?.Players ?? Enumerable.Empty<PlayerGameStats>())
				.Select(l => (Line: l, Risk: homeRisk))
			.Concat((game.AwayStats?.Players ?? Enumerable.Empty<PlayerGameStats>())
				.Select(l => (Line: l, Risk: awayRisk)));

		foreach (var (line, risk) in lines)
		{
			if (line.Minutes <= 0 || random.NextDouble() >= InjuryChance(line.Minutes) * risk)
				continue;

			var type = InjuryCatalog.PickRandom(random);
			int recoveryDays = (int)Math.Round(7 * (type.MinWeeks + random.NextDouble() * (type.MaxWeeks - type.MinWeeks)));
			var injury = new Injury(line.Player, type, game.Date, game.Date.AddDays(Math.Max(1, recoveryDays)));

			line.Player.Injury = injury;
			injuries.Add(injury);
		}

		return injuries;
	}
}
