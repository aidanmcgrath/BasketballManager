using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Rolls for injuries after a game. The more minutes a player logs, the more likely they get hurt,
/// with the risk climbing steeply past 40 minutes to discourage running starters into the ground.
/// Age matters too: older players get hurt more often, suffer serious injuries more often and heal
/// more slowly; young players rarely suffer season-ending injuries and bounce back faster.
/// </summary>
public static class InjurySimulator
{
	/// <summary>
	/// Injury chance per game at a given number of minutes played (including overtime).
	/// Values between points are blended linearly, so one extra minute never causes a big jump.
	///
	///   ~5 min: 0.2%   ~15 min: 0.4%   ~25 min: 0.8%   ~35 min: 1.4%   ~42 min: 3.2%   48+ min: 6%
	///
	/// (20% lower than the original curve, which had teams suffering about 9.5 injuries a season.)
	/// </summary>
	private static readonly (int Minutes, double Chance)[] RiskCurve =
	{
		(0, 0.0000),
		(1, 0.0016),
		(5, 0.0020),
		(15, 0.0040),
		(25, 0.0080),
		(35, 0.0140),
		(42, 0.0320),
		(48, 0.0600),
	};

	/// <summary>
	/// Multiplier on injury chance by age: young players are a bit more durable, and from 30 on the risk
	/// climbs 7% per year (a 35-year-old is ~1.4x as likely to get hurt as a 27-year-old).
	/// </summary>
	public static double AgeRiskMultiplier(int age) =>
		age <= 23 ? 0.85 :
		age <= 29 ? 1.0 :
		1.0 + 0.07 * (age - 29);

	/// <summary>
	/// Multiplier on recovery time by age: 2.5% faster per year under 29 and 2.5% slower per year over,
	/// from 0.8x (21 and under) to 1.25x (39+).
	/// </summary>
	public static double RecoveryTimeMultiplier(int age) =>
		Math.Clamp(1.0 + 0.025 * (age - 29), 0.8, 1.25);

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
			int age = line.Player.Age;
			if (line.Minutes <= 0 || random.NextDouble() >= InjuryChance(line.Minutes) * risk * AgeRiskMultiplier(age))
				continue;

			// Age shapes how bad it is (the worst injuries are rare for young players) and how fast they heal.
			var type = InjuryCatalog.PickRandom(random, age);
			double weeks = type.MinWeeks + random.NextDouble() * (type.MaxWeeks - type.MinWeeks);
			int recoveryDays = (int)Math.Round(7 * weeks * RecoveryTimeMultiplier(age));
			var injury = new Injury(line.Player, type, game.Date, game.Date.AddDays(Math.Max(1, recoveryDays)));

			line.Player.Injury = injury;
			injuries.Add(injury);
		}

		return injuries;
	}
}
