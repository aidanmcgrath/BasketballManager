using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Player morale (0-100%). How happy a player is changes how well he plays.
///
/// Effect: 60% is neutral (the player produces exactly what his ratings and minutes say). Above that he takes a
/// bigger share of his team's shots, free throws, assists, rebounds, steals and blocks; below it, a smaller
/// one: x1.4 at 90%, x0.71 at 30% (a 10 / 4 / 5 player at 60% is roughly 14 / 6 / 7 at 90%). The per-player
/// caps on a team's shots and assists still apply, so even 100% morale stays believable. Morale also nudges
/// a player's overall for team strength (who wins): +/-0.9 at 90% / 30%.
///
/// Around the league, players sit at about 55-65%. A new coach's players start around 30%: they don't want
/// to play for someone new. Only the user's players' morale changes for now:
///   - +1 for every win, -1 for every loss.
///   - Good players expect minutes (more the better they are). A healthy player who plays well short of that
///     loses morale each game, more the further short he is; one who gets them gains a little.
/// </summary>
public static class Morale
{
	public const double Neutral = 60;
	public const double Min = 0, Max = 100;

	// League-wide: players are mostly 55-65%.
	private const double LeagueMean = 60, LeagueStdDev = 2.5, LeagueMin = 52, LeagueMax = 68;

	// The user's team when a new game starts: about 30%, each player a little different.
	public const double NewCoachAverage = 30;
	private const double NewCoachStdDev = 4;

	/// <summary>Share multiplier per 30 points of morale above neutral (so 90% = x1.4).</summary>
	private const double StatMultiplierPer30 = 1.4;

	/// <summary>
	/// Effective overall points per point of morale away from neutral (for team strength). Kept small: a whole
	/// team at 30% plays about 1 overall point worse, enough to feel without sending a new coach into a spiral.
	/// </summary>
	private const double OverallPerMoralePoint = 0.03;

	public const int WinChange = 1, LossChange = -1;

	/// <summary>Minutes short of what he expects before a player gets upset.</summary>
	private const int MinutesTolerance = 4;

	/// <summary>Morale lost per game per minute short of his expectation (beyond the tolerance).</summary>
	private const double LossPerMinuteShort = 0.1;

	/// <summary>Morale gained per game by a player who expects minutes and gets them.</summary>
	private const double GainForExpectedMinutes = 0.25;

	/// <summary>Multiplier on a player's share of his team's production (1 at 60%).</summary>
	public static double StatMultiplier(Player player) =>
		Math.Pow(StatMultiplierPer30, (player.Morale - Neutral) / 30.0);

	/// <summary>Overall adjusted for morale, for how much the player helps his team win.</summary>
	public static double EffectiveOverall(Player player) => player.Overall + (player.Morale - Neutral) * OverallPerMoralePoint;

	/// <summary>
	/// Minutes per game a player expects. Only good players care (the league average is about 77): nothing at
	/// 76 or below, ~10 for an 80, ~20 for an 84, ~30 for an 88, and 36 for a star.
	/// </summary>
	public static int ExpectedMinutes(Player player) => Math.Clamp((int)Math.Round((player.Overall - 76) * 2.5), 0, 36);

	/// <summary>Gives every player a league-typical morale (about 55-65%).</summary>
	public static void AssignLeagueMorale(IEnumerable<Player> players, Random random)
	{
		foreach (var player in players)
			player.Morale = Math.Round(Math.Clamp(random.NextGaussian(LeagueMean, LeagueStdDev), LeagueMin, LeagueMax), 1);
	}

	/// <summary>
	/// A new coach takes over <paramref name="team"/>: every player's morale drops so the team averages about
	/// 30%. Players keep their differences from each other (plus a little variety), so happier players stay
	/// happier. Returns the old values (to undo it if the user picks a different team).
	/// </summary>
	public static Dictionary<Player, double> ApplyNewCoach(Team team, Random random)
	{
		var before = team.Roster.ToDictionary(p => p, p => p.Morale);
		if (team.Roster.Count == 0)
			return before;
		double drop = team.Roster.Average(p => p.Morale) - NewCoachAverage;
		foreach (var player in team.Roster)
			player.Morale = Math.Round(Math.Clamp(player.Morale - drop + random.NextGaussian(0, NewCoachStdDev), 10, 55), 1);
		// Re-center so the average lands right on target after the variety (and the clamping).
		double offset = NewCoachAverage - team.Roster.Average(p => p.Morale);
		foreach (var player in team.Roster)
			player.Morale = Math.Round(Math.Clamp(player.Morale + offset, Min, Max), 1);
		return before;
	}

	/// <summary>
	/// After one of the user's games: +1 for a win / -1 for a loss for everyone on the roster, and less for each
	/// healthy player who played well short of the minutes he expects.
	/// </summary>
	public static void AfterGame(Game game, Team team)
	{
		if (!game.Involves(team) || game.Winner is not { } winner || game.StatsFor(team) is not { } stats)
			return;
		int result = winner == team ? WinChange : LossChange;
		var minutesPlayed = stats.Players.ToDictionary(l => l.Player, l => l.Minutes);

		foreach (var player in team.Roster)
		{
			double change = result;
			if (!player.IsInjuredOn(game.Date))
			{
				int expected = ExpectedMinutes(player);
				int shortBy = expected - minutesPlayed.GetValueOrDefault(player);
				if (shortBy > MinutesTolerance)
					change -= shortBy * LossPerMinuteShort;
				else if (expected > 0 && shortBy <= 0)
					change += GainForExpectedMinutes;
			}
			// The coach's Personality Hire perk makes gains bigger and losses smaller.
			change = CoachPerks.AdjustMoraleChange(team.HeadCoach, change);
			player.Morale = Math.Round(Math.Clamp(player.Morale + change, Min, Max), 1);
		}
	}
}
