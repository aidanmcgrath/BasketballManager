using System;
using System.Collections.Generic;
using System.Linq;

public static class LeagueFactory
{
	public const int RosterSize = 15;

	/// <summary>A new game always begins with the 2026-27 season.</summary>
	public const int FirstSeasonStartYear = 2026;

	/// <summary>
	/// Creates a fresh league: all 30 NBA teams, each with a newly generated roster,
	/// plus the full schedule for the first season. The game starts on opening night.
	/// </summary>
	public static League CreateNewLeague(Random? random = null)
	{
		random ??= Random.Shared;

		var teams = CreateNbaTeams();
		foreach (var team in teams)
		{
			// Every team gets a head coach; the user takes over theirs once they pick a team.
			team.HeadCoach = Coach.Generate(random);

			// Real players (where they've been added) come first; generated players fill out the roster.
			var realPlayers = RealPlayers.CreateFor(team);
			team.Roster.AddRange(realPlayers);
			team.Roster.AddRange(PlayerFactory.GenerateRoster(RosterSize, random, realPlayers));
			// Veterans get a made-up record of their seasons before the game starts.
			foreach (var player in team.Roster)
				CareerHistoryGenerator.Generate(player, random);
			// No team starts under the salary floor: made-up contracts are bumped up (real players' aren't).
			SalaryCap.RaiseToFloor(team, team.Roster.Except(realPlayers));
			Lineup.AssignDefaultMinutes(team);
			// Every team (including the user's, until they change it) starts with the offense that suits its roster.
			team.OffensiveStrategy = OffensiveStrategies.BestFit(team, ScheduleGenerator.OpeningDay(FirstSeasonStartYear));
			team.DefensiveStrategy = DefensiveStrategies.BestFit(team, ScheduleGenerator.OpeningDay(FirstSeasonStartYear));
		}

		var games = ScheduleGenerator.Generate(teams, FirstSeasonStartYear, random);
		var season = new Season(FirstSeasonStartYear, games, ScheduleGenerator.OpeningDay(FirstSeasonStartYear));

		var league = new League(teams, season);
		// Unsigned players available to sign during the season.
		RosterMoves.TopUpFreeAgentPool(league, random);
		// Every player (real or made up) starts with a league-typical morale of about 55-65%.
		Morale.AssignLeagueMorale(teams.SelectMany(t => t.Roster).Concat(league.FreeAgents), random);
		return league;
	}

	/// <summary>Creates the 30 NBA teams with their divisions and primary/secondary colors.</summary>
	public static List<Team> CreateNbaTeams() => new()
	{
		// Eastern Conference - Atlantic
		new("BOS", "Boston", "Celtics", Division.Atlantic, new("#007A33", "#BA9653")),
		new("BKN", "Brooklyn", "Nets", Division.Atlantic, new("#000000", "#FFFFFF")),
		new("NYK", "New York", "Knicks", Division.Atlantic, new("#006BB6", "#F58426")),
		new("PHI", "Philadelphia", "76ers", Division.Atlantic, new("#006BB6", "#ED174C")),
		new("TOR", "Toronto", "Raptors", Division.Atlantic, new("#CE1141", "#000000")),

		// Eastern Conference - Central
		new("CHI", "Chicago", "Bulls", Division.Central, new("#CE1141", "#000000")),
		new("CLE", "Cleveland", "Cavaliers", Division.Central, new("#860038", "#FDBB30")),
		new("DET", "Detroit", "Pistons", Division.Central, new("#C8102E", "#1D42BA")),
		new("IND", "Indiana", "Pacers", Division.Central, new("#002D62", "#FDBB30")),
		new("MIL", "Milwaukee", "Bucks", Division.Central, new("#00471B", "#EEE1C6")),

		// Eastern Conference - Southeast
		new("ATL", "Atlanta", "Hawks", Division.Southeast, new("#E03A3E", "#C1D32F")),
		new("CHA", "Charlotte", "Hornets", Division.Southeast, new("#1D1160", "#00788C")),
		new("MIA", "Miami", "Heat", Division.Southeast, new("#98002E", "#F9A01B")),
		new("ORL", "Orlando", "Magic", Division.Southeast, new("#0077C0", "#C4CED4")),
		new("WAS", "Washington", "Wizards", Division.Southeast, new("#002B5C", "#E31837")),

		// Western Conference - Northwest
		new("DEN", "Denver", "Nuggets", Division.Northwest, new("#0E2240", "#FEC524")),
		new("MIN", "Minnesota", "Timberwolves", Division.Northwest, new("#0C2340", "#236192")),
		new("OKC", "Oklahoma City", "Thunder", Division.Northwest, new("#007AC1", "#EF3B24")),
		new("POR", "Portland", "Trail Blazers", Division.Northwest, new("#E03A3E", "#000000")),
		new("UTA", "Utah", "Jazz", Division.Northwest, new("#002B5C", "#F9A01B")),

		// Western Conference - Pacific
		new("GSW", "Golden State", "Warriors", Division.Pacific, new("#1D428A", "#FFC72C")),
		new("LAC", "LA", "Clippers", Division.Pacific, new("#C8102E", "#1D428A")),
		new("LAL", "Los Angeles", "Lakers", Division.Pacific, new("#552583", "#FDB927")),
		new("PHX", "Phoenix", "Suns", Division.Pacific, new("#1D1160", "#E56020")),
		new("SAC", "Sacramento", "Kings", Division.Pacific, new("#5A2D81", "#63727A")),

		// Western Conference - Southwest
		new("DAL", "Dallas", "Mavericks", Division.Southwest, new("#00538C", "#002B5E")),
		new("HOU", "Houston", "Rockets", Division.Southwest, new("#CE1141", "#000000")),
		new("MEM", "Memphis", "Grizzlies", Division.Southwest, new("#5D76A9", "#12173F")),
		new("NOP", "New Orleans", "Pelicans", Division.Southwest, new("#0C2340", "#C8102E")),
		new("SAS", "San Antonio", "Spurs", Division.Southwest, new("#C4CED4", "#000000")),
	};
}
