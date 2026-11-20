using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// Decides the end-of-season awards from the regular season (box scores, standings and ratings), records
/// them in each winner's career, and builds what each award screen shows.
///
/// Every award uses a per-game "impact" number built from the box score (scoring, rebounding, playmaking and
/// defensive stats, minus turnovers and missed shots), then:
///   MVP  - impact, scaled up for players on winning teams (the best player on a great team usually wins).
///   DPOY - defensive ratings (awareness plus the better of perimeter/interior defense, weighted by minutes),
///          steals, blocks and defensive rebounds, plus a bonus if his team allowed few points.
///   ROY  - impact among first-year players.
///   6MOY - impact among players who came off the bench in most of their games (a "start" is being one of
///          his team's five biggest minute-getters in a game).
///   All-NBA - two guards, two forwards and a center per team, ranked by the MVP score: the best at each
///          spot make the First Team, the next best the Second Team.
///   COY  - wins compared with what the roster's talent predicted: each team's wins are fitted against its
///          rotation strength (minutes-weighted overall) across the league, and the coach whose team beat that line by the most wins
///          (with a little extra for total wins). Only winning teams qualify.
/// Players need to have played most of the season (65% of games, like the NBA; less for rookies) to qualify.
/// </summary>
public static class AwardCalculator
{
	/// <summary>Share of the schedule a player must have played to qualify (the NBA's 65-game rule).</summary>
	private const double MinGamesShare = 0.65;

	/// <summary>Rookies need fewer games (half the schedule).</summary>
	private const double RookieMinGamesShare = 0.5;

	/// <summary>Defensive Player of the Year candidates need real minutes.</summary>
	private const double DefenseMinMinutes = 24;

	private const int FinalistCount = 2;

	/// <summary>Coach XP the user earns when they (or one of their players) win.</summary>
	public const int CoachOfTheYearXp = 2500;
	public const int PlayerAwardXp = 750;
	public const int AllNbaFirstTeamXp = 500;
	public const int AllNbaSecondTeamXp = 300;

	/// <summary>A player's regular season, as the award formulas need it.</summary>
	private sealed class Candidate
	{
		public required Player Player { get; init; }
		public required Team Team { get; init; }
		public required PlayerSeasonStats Stats { get; init; }
		public int Starts { get; set; }
		public int Games => Stats.GamesPlayed;
		public double MinutesPerGame => Stats.MinutesPerGame;

		/// <summary>Per-game box score impact.</summary>
		public double Impact =>
			Stats.PointsPerGame
			+ 0.85 * Stats.ReboundsPerGame
			+ 1.3 * Stats.AssistsPerGame
			+ 1.6 * (Stats.StealsPerGame + Stats.BlocksPerGame)
			- 1.2 * Stats.TurnoversPerGame
			- 0.45 * PerGame(Stats.FieldGoalsAttempted - Stats.FieldGoalsMade)
			- 0.25 * PerGame(Stats.FreeThrowsAttempted - Stats.FreeThrowsMade);

		public double PerGame(int total) => Games == 0 ? 0 : (double)total / Games;
	}

	/// <summary>
	/// Works out every award for the season that just finished (in presentation order), adds each one to the
	/// winner's career count, and notes the coach XP the user earns.
	/// </summary>
	public static List<AwardResult> Calculate(League league, Team? userTeam)
	{
		var season = league.Season;
		var candidates = BuildCandidates(season);
		int gamesPerTeam = ScheduleGenerator.GamesPerTeam;
		var records = league.Teams.ToDictionary(t => t, season.RecordFor);

		var results = new List<AwardResult>();
		void AddPlayerAward(AwardType type, IEnumerable<Candidate> pool, Func<Candidate, double> score,
			Func<Candidate, List<AwardStat>> stats, Func<Candidate, string> note)
		{
			var ranked = pool.OrderByDescending(score).ToList();
			if (ranked.Count == 0)
				return;
			var winner = ranked[0];
			bool isUsers = winner.Team == userTeam;
			results.Add(new AwardResult
			{
				Type = type,
				WinnerName = winner.Player.FullName,
				Role = winner.Player.Position.DisplayName(),
				TeamAbbreviation = winner.Team.Abbreviation,
				IsUsers = isUsers,
				Note = note(winner),
				CareerCount = winner.Player.CareerHistory.AddAward(type),
				Stats = stats(winner),
				Finalists = ranked.Skip(1).Take(FinalistCount).Select(c => $"{c.Player.FullName} ({c.Team.Abbreviation})").ToList(),
				XpEarned = isUsers ? PlayerAwardXp : 0,
			});
		}

		// Eligibility: enough games, loosened if (oddly) nobody qualifies.
		List<Candidate> Qualified(IEnumerable<Candidate> pool, double share)
		{
			var list = pool.ToList();
			var qualified = list.Where(c => c.Games >= share * gamesPerTeam).ToList();
			return qualified.Count > 0 ? qualified : list;
		}

		// The MVP formula also ranks players for the All-NBA teams.
		double MvpScore(Candidate c) => c.Impact * (0.55 + 0.9 * records[c.Team].WinPct);

		// --- MVP ---
		AddPlayerAward(AwardType.MostValuablePlayer,
			Qualified(candidates, MinGamesShare),
			MvpScore,
			c => ScoringLine(c, records[c.Team]),
			c => $"Led the {c.Team.Name} to a {records[c.Team].Display} record ({ConferenceFinish(season, c.Team)})");

		// --- Defensive Player of the Year ---
		var pointsAllowed = league.Teams.ToDictionary(t => t,
			t => records[t].GamesPlayed == 0 ? 0 : (double)records[t].PointsAgainst / records[t].GamesPlayed);
		double leagueAllowed = pointsAllowed.Values.Average();
		var defenseRank = pointsAllowed.OrderBy(kv => kv.Value).Select((kv, i) => (kv.Key, i + 1)).ToDictionary(x => x.Key, x => x.Item2);
		AddPlayerAward(AwardType.DefensivePlayerOfTheYear,
			Qualified(candidates.Where(c => c.MinutesPerGame >= DefenseMinMinutes), MinGamesShare),
			c => (DefenseRating(c.Player) - 70) * 0.35 * (c.MinutesPerGame / 34)
				+ 2.5 * c.Stats.StealsPerGame
				+ 2.0 * c.Stats.BlocksPerGame
				+ 0.25 * c.PerGame(c.Stats.DefensiveRebounds)
				+ 0.25 * (leagueAllowed - pointsAllowed[c.Team]),
			c => new List<AwardStat>
			{
				new("SPG", One(c.Stats.StealsPerGame)),
				new("BPG", One(c.Stats.BlocksPerGame)),
				new("DRPG", One(c.PerGame(c.Stats.DefensiveRebounds))),
				new("RPG", One(c.Stats.ReboundsPerGame)),
				new("MPG", One(c.MinutesPerGame)),
				new("GP", c.Games.ToString()),
			},
			c => $"Anchored a {c.Team.Name} defense that allowed {One(pointsAllowed[c.Team])} points per game " +
				$"({Ordinal(defenseRank[c.Team])} in the league)");

		// --- Rookie of the Year ---
		AddPlayerAward(AwardType.RookieOfTheYear,
			Qualified(candidates.Where(c => c.Player.YearsOfExperience == 0), RookieMinGamesShare),
			c => c.Impact * (0.9 + 0.2 * records[c.Team].WinPct),
			c => ScoringLine(c, records[c.Team]),
			c => $"Age {c.Player.Age}, in his first NBA season with the {c.Team.Name}");

		// --- Sixth Man of the Year: came off the bench in more games than he started ---
		AddPlayerAward(AwardType.SixthManOfTheYear,
			Qualified(candidates.Where(c => c.Starts * 2 < c.Games), MinGamesShare),
			c => c.Impact,
			c =>
			{
				var line = ScoringLine(c, records[c.Team]);
				line[^1] = new AwardStat("GP / GS", $"{c.Games} / {c.Starts}");
				return line;
			},
			c => $"Came off the bench in {c.Games - c.Starts} of his {c.Games} games for the {c.Team.Name}");

		// --- All-NBA teams (Second Team shown first, building up to the First Team) ---
		var (firstTeam, secondTeam) = PickAllNbaTeams(Qualified(candidates, MinGamesShare), MvpScore);
		results.Add(AllNbaAward(AwardType.AllNbaSecondTeam, secondTeam, records, userTeam, AllNbaSecondTeamXp));
		results.Add(AllNbaAward(AwardType.AllNbaFirstTeam, firstTeam, records, userTeam, AllNbaFirstTeamXp));

		// --- Coach of the Year ---
		if (CoachOfTheYear(league, season, records, userTeam) is { } coachAward)
			results.Add(coachAward);

		return results;
	}

	/// <summary>All-NBA slots: two guards, two forwards and a center.</summary>
	private static readonly (string Slot, Position[] Positions, int Count)[] AllNbaSlots =
	{
		("G", new[] { Position.PointGuard, Position.ShootingGuard }, 2),
		("F", new[] { Position.SmallForward, Position.PowerForward }, 2),
		("C", new[] { Position.Center }, 1),
	};

	/// <summary>
	/// Fills each slot with the best players at those positions (by the MVP score): the top ones make the
	/// First Team, the next ones the Second Team.
	/// </summary>
	private static (List<(Candidate Player, string Slot)> First, List<(Candidate Player, string Slot)> Second) PickAllNbaTeams(
		List<Candidate> pool, Func<Candidate, double> score)
	{
		var first = new List<(Candidate, string)>();
		var second = new List<(Candidate, string)>();
		foreach (var (slot, positions, count) in AllNbaSlots)
		{
			var ranked = pool.Where(c => positions.Contains(c.Player.Position)).OrderByDescending(score).ToList();
			first.AddRange(ranked.Take(count).Select(c => (c, slot)));
			second.AddRange(ranked.Skip(count).Take(count).Select(c => (c, slot)));
		}
		return (first, second);
	}

	/// <summary>An All-NBA team: each player's line, and his career count for this team.</summary>
	private static AwardResult AllNbaAward(AwardType type, List<(Candidate Player, string Slot)> team,
		Dictionary<Team, TeamRecord> records, Team? userTeam, int xpPerPlayer)
	{
		var members = team.Select(m => new AwardTeamMember
		{
			Name = m.Player.Player.FullName,
			Slot = m.Slot,
			Position = m.Player.Player.Position.Abbreviation(),
			TeamAbbreviation = m.Player.Team.Abbreviation,
			IsUsers = m.Player.Team == userTeam,
			CareerCount = m.Player.Player.CareerHistory.AddAward(type),
			Stats = new List<AwardStat>
			{
				new("PPG", One(m.Player.Stats.PointsPerGame)),
				new("RPG", One(m.Player.Stats.ReboundsPerGame)),
				new("APG", One(m.Player.Stats.AssistsPerGame)),
			},
		}).ToList();

		int yours = members.Count(m => m.IsUsers);
		return new AwardResult
		{
			Type = type,
			Role = "",
			IsUsers = yours > 0,
			Note = yours switch
			{
				0 => "",
				1 => $"{members.First(m => m.IsUsers).Name} represents your team.",
				_ => $"{yours} of your players made the team!",
			},
			Members = members,
			XpEarned = yours * xpPerPlayer,
		};
	}

	/// <summary>Every player who played this regular season, with his totals, his team and how many games he started.</summary>
	private static List<Candidate> BuildCandidates(Season season)
	{
		var teamOf = new Dictionary<Player, Team>();
		var starts = new Dictionary<Player, int>();
		foreach (var game in season.Games.Where(g => g.IsPlayed))
		{
			foreach (var side in new[] { game.HomeStats!, game.AwayStats! })
			{
				foreach (var line in side.Players)
					teamOf[line.Player] = side.Team; // the team he finished the season with
				// "Starters" are the five who played the most minutes that night.
				foreach (var line in side.Players.OrderByDescending(l => l.Minutes).Take(5))
					starts[line.Player] = starts.GetValueOrDefault(line.Player) + 1;
			}
		}

		return teamOf
			.Where(kv => season.StatsFor(kv.Key) is { GamesPlayed: > 0 })
			.Select(kv => new Candidate
			{
				Player = kv.Key,
				Team = kv.Value,
				Stats = season.StatsFor(kv.Key)!,
				Starts = starts.GetValueOrDefault(kv.Key),
			})
			.ToList();
	}

	/// <summary>
	/// Coach of the Year: fits wins against team overall rating across the league (least squares), then picks
	/// the coach whose team beat its expected wins by the most (plus a little for total wins). Winning teams only.
	/// </summary>
	private static AwardResult? CoachOfTheYear(League league, Season season, Dictionary<Team, TeamRecord> records, Team? userTeam)
	{
		var teams = league.Teams.Where(t => t.HeadCoach is not null && records[t].GamesPlayed > 0).ToList();
		if (teams.Count < 2)
			return null;

		// Talent = the rotation's minutes-weighted overall (what the game simulation runs on), so a team built
		// around one superstar is expected to win like one.
		var talent = teams.ToDictionary(t => t, RotationStrength);
		double meanTalent = talent.Values.Average();
		double meanWins = teams.Average(t => (double)records[t].Wins);
		double covariance = teams.Sum(t => (talent[t] - meanTalent) * (records[t].Wins - meanWins));
		double variance = teams.Sum(t => Math.Pow(talent[t] - meanTalent, 2));
		double slope = variance == 0 ? 0 : covariance / variance;
		double Expected(Team t) => meanWins + slope * (talent[t] - meanTalent);

		double gamesPerTeam = ScheduleGenerator.GamesPerTeam;
		var ranked = teams
			.OrderByDescending(t => records[t].WinPct > 0.5 ? 1 : 0)
			.ThenByDescending(t => records[t].Wins - Expected(t) + 0.2 * (records[t].Wins - gamesPerTeam / 2))
			.ToList();

		var team = ranked[0];
		var coach = team.HeadCoach!;
		var record = records[team];
		int expected = (int)Math.Round(Math.Clamp(Expected(team), 0, gamesPerTeam));
		int overallRank = league.Teams.OrderByDescending(t => t.Overall).ToList().IndexOf(team) + 1;
		bool isUsers = team == userTeam;
		int beat = record.Wins - expected;

		return new AwardResult
		{
			Type = AwardType.CoachOfTheYear,
			WinnerName = coach.FullName,
			Role = "Head Coach",
			TeamAbbreviation = team.Abbreviation,
			IsUsers = isUsers,
			Note = beat > 0
				? $"Projected for about {expected} wins, the {team.Name} won {record.Wins}"
				: $"Led the {team.Name} to {record.Wins} wins",
			CareerCount = coach.AddAward(AwardType.CoachOfTheYear),
			Stats = new List<AwardStat>
			{
				new("Record", record.Display),
				new("Win %", record.WinPct.ToString(".000", CultureInfo.InvariantCulture)),
				new("Finish", ConferenceFinish(season, team)),
				new("Projected", $"{expected} W"),
				new("vs Projection", beat >= 0 ? $"+{beat}" : beat.ToString()),
				new("Point Diff", record.PointDifferentialPerGame.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)),
				new("Team OVR", $"{team.Overall} ({Ordinal(overallRank)})"),
			},
			Finalists = ranked.Skip(1).Take(FinalistCount).Select(t => $"{t.HeadCoach!.FullName} ({t.Abbreviation})").ToList(),
			XpEarned = isUsers ? CoachOfTheYearXp : 0,
		};
	}

	/// <summary>
	/// A team's talent: the minutes-weighted overall of its rotation, ignoring injuries (a coach who wins
	/// through injuries gets credit for it). Falls back to the team overall if nobody has minutes.
	/// </summary>
	private static double RotationStrength(Team team)
	{
		var rotation = team.Roster.Where(p => p.AssignedMinutes > 0).ToList();
		int minutes = rotation.Sum(p => p.AssignedMinutes);
		return minutes == 0 ? team.Overall : rotation.Sum(p => (double)p.Overall * p.AssignedMinutes) / minutes;
	}

	/// <summary>Defensive ability from ratings: awareness plus his better defensive specialty (and a bit of the other).</summary>
	private static double DefenseRating(Player p)
	{
		var r = p.Ratings;
		int best = Math.Max(r.PerimeterDefense, r.InteriorDefense);
		int other = Math.Min(r.PerimeterDefense, r.InteriorDefense);
		return (r.DefensiveAwareness + best + 0.5 * other) / 2.5;
	}

	/// <summary>The usual stat line: points, rebounds, assists, shooting, minutes, games.</summary>
	private static List<AwardStat> ScoringLine(Candidate c, TeamRecord record) => new()
	{
		new("PPG", One(c.Stats.PointsPerGame)),
		new("RPG", One(c.Stats.ReboundsPerGame)),
		new("APG", One(c.Stats.AssistsPerGame)),
		new("FG%", Pct(c.Stats.FieldGoalPct)),
		new("3P%", Pct(c.Stats.ThreePointPct)),
		new("MPG", One(c.MinutesPerGame)),
		new("Team", record.Display),
	};

	/// <summary>e.g. "2nd in the East".</summary>
	private static string ConferenceFinish(Season season, Team team)
	{
		int rank = season.Standings(team.Conference).FindIndex(r => r.Team == team) + 1;
		string conference = team.Conference == Conference.Eastern ? "East" : "West";
		return $"{Ordinal(rank)} in the {conference}";
	}

	private static string One(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

	private static string Pct(double share) => (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";

	public static string Ordinal(int n)
	{
		string suffix = (n % 100) is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" };
		return $"{n}{suffix}";
	}
}
