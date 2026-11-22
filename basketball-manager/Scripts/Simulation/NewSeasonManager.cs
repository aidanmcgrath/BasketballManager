using System;
using System.Linq;

/// <summary>The last offseason step: turning the page to a new season.</summary>
public static class NewSeasonManager
{
	/// <summary>Chance an unsigned free agent leaves the league before the season (higher for weak players).</summary>
	private const double UnsignedLeaveChance = 0.25;
	private const double UnsignedLeaveChanceLow = 0.5;
	private const int UnsignedLowOverall = 70;

	/// <summary>At most this many free agents (the best ones) stick around into the season.</summary>
	private const int MaxFreeAgents = 80;

	/// <summary>
	/// Starts the next season:
	///   - last season's stats are added to every veteran's career totals (this year's rookies have none yet)
	///   - AI teams sign free agents until they have enough players, then reset their rotations and strategies
	///   - the user's rotation is kept, unless it no longer adds up to 240 minutes (then it's auto-assigned)
	///   - a new schedule is made, and the calendar moves to opening night
	/// Some unsigned free agents leave the league (weaker and older ones more often); the rest stay available.
	/// </summary>
	public static Season Start(League league, Team userTeam, Random random)
	{
		var finished = league.Season;
		int year = finished.StartYear + 1;
		var openingDay = ScheduleGenerator.OpeningDay(year);

		foreach (var player in league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents))
		{
			if (player.YearsOfExperience > 0)
				player.CareerHistory.AddSeason(finished.StatsFor(player));
		}

		// AI teams fill out their rosters (this also re-does their rotations).
		FreeAgencyManager.Finish(league, userTeam, new Offseason(), random);

		// Players nobody signed drift out of the league, so the free-agent pool doesn't keep growing.
		foreach (var player in league.FreeAgents.ToList())
		{
			double chance = Math.Max(RetirementSimulator.BaseChance(player.Age, player.Overall),
				player.Overall < UnsignedLowOverall ? UnsignedLeaveChanceLow : UnsignedLeaveChance);
			if (random.NextDouble() < chance)
				league.FreeAgents.Remove(player);
		}
		foreach (var extra in league.FreeAgents.OrderByDescending(p => p.Overall).Skip(MaxFreeAgents).ToList())
			league.FreeAgents.Remove(extra);
		// Fringe young players and fading veterans fill out the pool for in-season signings.
		RosterMoves.TopUpFreeAgentPool(league, random);
		foreach (var team in league.Teams.Where(t => t != userTeam))
		{
			Lineup.AssignDefaultMinutes(team, openingDay);
			team.OffensiveStrategy = OffensiveStrategies.BestFit(team, openingDay);
			team.DefensiveStrategy = DefensiveStrategies.BestFit(team, openingDay);
		}

		if (userTeam.Roster.Sum(p => p.AssignedMinutes) != Lineup.TeamMinutesPerGame
			|| Lineup.InjuredWithMinutes(userTeam, openingDay).Count > 0)
			Lineup.AssignDefaultMinutes(userTeam, openingDay);

		var season = new Season(year, ScheduleGenerator.Generate(league.Teams, year, random), openingDay);
		league.Season = season;
		return season;
	}
}
