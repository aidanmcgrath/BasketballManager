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

	public static bool IsBad(double points) => points <= BadThreshold;
}
