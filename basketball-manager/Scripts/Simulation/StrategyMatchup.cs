using System;

/// <summary>
/// How a team's strategies match up against a specific opponent's, in points per game
/// (positive = an edge for the team). Shared by the Game Strategy screen and the pre-game warning.
/// </summary>
public static class StrategyMatchup
{
	/// <summary>At or below this many points per game, a strategy is rated "Bad".</summary>
	public const double BadThreshold = -1.0;

	/// <summary>Value of <paramref name="offense"/> for <paramref name="team"/> against the opponent's defense.</summary>
	public static double OffensePoints(Team team, OffensiveStrategy offense, Team opponent, DateOnly date) =>
		// Their defense's matchup advantage against our offense is our disadvantage.
		-DefensiveStrategies.MatchupPoints(opponent.DefensiveStrategy, offense, Lineup.GetGameMinutes(team, date));

	/// <summary>Value of <paramref name="defense"/> for <paramref name="team"/> against the opponent's offense.</summary>
	public static double DefensePoints(DefensiveStrategy defense, Team opponent, DateOnly date) =>
		DefensiveStrategies.MatchupPoints(defense, opponent.OffensiveStrategy, Lineup.GetGameMinutes(opponent, date));

	/// <summary>
	/// Total value of <paramref name="team"/>'s current offense in its game against <paramref name="opponent"/>:
	/// roster fit plus matchup, after the head coach's Offensive Guru perk. This is the number shown on the
	/// Game Strategy screen's matchup line.
	/// </summary>
	public static double OffenseTotal(Team team, Team opponent, DateOnly date) =>
		CoachPerks.BoostOffense(team.HeadCoach,
			OffensiveStrategies.FitPoints(team.OffensiveStrategy, Lineup.GetGameMinutes(team, date))
			+ OffensePoints(team, team.OffensiveStrategy, opponent, date));

	/// <summary>Total value of <paramref name="team"/>'s current defense against <paramref name="opponent"/>: roster fit plus matchup, after Defensive Guru.</summary>
	public static double DefenseTotal(Team team, Team opponent, DateOnly date) =>
		CoachPerks.BoostDefense(team.HeadCoach,
			DefensiveStrategies.FitPoints(team.DefensiveStrategy, Lineup.GetGameMinutes(team, date))
			+ DefensePoints(team.DefensiveStrategy, opponent, date));

	public static bool IsBad(double points) => points <= BadThreshold;
}
