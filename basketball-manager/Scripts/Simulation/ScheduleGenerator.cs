using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Builds an NBA-style regular season schedule.
///
/// Opponents follow the real NBA 82-game formula:
///   - 4 games vs each of the 4 division rivals (16)
///   - 4 games vs 6 of the 10 other same-conference teams, 3 games vs the other 4 (36)
///   - 2 games vs each of the 15 other-conference teams (30)
/// Every team plays 41 home and 41 away games.
///
/// Dates run from a mid/late-October Tuesday to a mid-April Sunday, with no games
/// on Thanksgiving, Christmas Eve, or during the All-Star break.
/// </summary>
public static class ScheduleGenerator
{
	public const int GamesPerTeam = 82;

	// --- Date-assignment tuning ---

	/// <summary>Opening night is a small showcase slate, like the real NBA.</summary>
	private const int MinOpeningNightGames = 2;
	private const int MaxOpeningNightGames = 3;

	/// <summary>How much the number of games varies from day to day (standard deviation).</summary>
	private const double DailyGameCountStdDev = 1.5;
	private const int MinGamesPerDay = 1;

	/// <summary>
	/// A team can be given at most this many back-to-backs (games on consecutive days) in the main pass.
	/// The leftover-game fallback can add one or two more, landing most teams around 13-16, like the real NBA.
	/// </summary>
	private const int MaxBackToBacksPerTeam = 13;

	/// <summary>A team must be at least this many games behind pace to be given a back-to-back.</summary>
	private const double BackToBackMinGamesBehind = 1.0;

	/// <summary>Discourages the same two teams meeting again within this many days.</summary>
	private const int RematchCooldownDays = 10;
	private const double RematchPenalty = 2.0;

	/// <summary>
	/// Random jitter added to each game's priority. Priorities otherwise differ in whole
	/// numbers, so this mainly breaks ties between equally urgent games.
	/// </summary>
	private const double PriorityNoise = 0.9;

	// Fallback placement costs for leftover games (lower is better).
	private const int CostBackToBack = 1;
	private const int CostThreeInThree = 20;
	private const int CostOpeningNight = 1000;

	/// <summary>Generates every game in the league for the season starting in <paramref name="startYear"/>.</summary>
	public static List<Game> Generate(IReadOnlyList<Team> teams, int startYear, Random? random = null)
	{
		random ??= Random.Shared;
		var matchups = CreateMatchups(teams, random);
		var gameDays = GetGameDays(startYear);
		return AssignDates(matchups, gameDays, teams, random)
			.OrderBy(g => g.Date)
			.ToList();
	}

	// ---------------------------------------------------------------------
	// Calendar
	// ---------------------------------------------------------------------

	/// <summary>Opening night: the first Tuesday on or after October 19.</summary>
	public static DateOnly OpeningDay(int startYear) =>
		NextOnOrAfter(new DateOnly(startYear, 10, 19), DayOfWeek.Tuesday);

	/// <summary>Final day of the regular season: the first Sunday on or after April 9.</summary>
	public static DateOnly FinalDay(int startYear) =>
		NextOnOrAfter(new DateOnly(startYear + 1, 4, 9), DayOfWeek.Sunday);

	/// <summary>All-Star Sunday: the first Sunday on or after February 13.</summary>
	public static DateOnly AllStarSunday(int startYear) =>
		NextOnOrAfter(new DateOnly(startYear + 1, 2, 13), DayOfWeek.Sunday);

	/// <summary>Every date in the regular season on which games can be played.</summary>
	public static List<DateOnly> GetGameDays(int startYear)
	{
		var noGameDays = new HashSet<DateOnly>
		{
			NextOnOrAfter(new DateOnly(startYear, 11, 22), DayOfWeek.Thursday), // Thanksgiving (4th Thursday)
			new DateOnly(startYear, 12, 24),                                    // Christmas Eve
		};

		// All-Star break: Friday before through Wednesday after All-Star Sunday.
		var allStarSunday = AllStarSunday(startYear);
		for (int offset = -2; offset <= 3; offset++)
			noGameDays.Add(allStarSunday.AddDays(offset));

		var days = new List<DateOnly>();
		for (var day = OpeningDay(startYear); day <= FinalDay(startYear); day = day.AddDays(1))
		{
			if (!noGameDays.Contains(day))
				days.Add(day);
		}
		return days;
	}

	private static DateOnly NextOnOrAfter(DateOnly date, DayOfWeek dayOfWeek)
	{
		int daysAhead = ((int)dayOfWeek - (int)date.DayOfWeek + 7) % 7;
		return date.AddDays(daysAhead);
	}

	// ---------------------------------------------------------------------
	// Who plays whom
	// ---------------------------------------------------------------------

	/// <summary>Creates every game as a (home, away) pair, without dates.</summary>
	private static List<(Team Home, Team Away)> CreateMatchups(IReadOnlyList<Team> teams, Random random)
	{
		var matchups = new List<(Team Home, Team Away)>();

		void AddSeries(Team a, Team b, int aHomeGames, int bHomeGames)
		{
			for (int i = 0; i < aHomeGames; i++) matchups.Add((a, b));
			for (int i = 0; i < bHomeGames; i++) matchups.Add((b, a));
		}

		// Division rivals (4 games: 2 home, 2 away) and other conference (2 games: 1 home, 1 away).
		for (int i = 0; i < teams.Count; i++)
		{
			for (int j = i + 1; j < teams.Count; j++)
			{
				var a = teams[i];
				var b = teams[j];
				if (a.Division == b.Division)
					AddSeries(a, b, 2, 2);
				else if (a.Conference != b.Conference)
					AddSeries(a, b, 1, 1);
			}
		}

		// Same conference, different division: for each pair of divisions, every team plays
		// 2 of the other division's teams 3 times and the remaining 3 teams 4 times.
		//
		// Shuffling division B and pairing team A[i] with B[i] and B[i+1] gives each team
		// exactly two 3-game opponents. Going around that loop, each team hosts the extra
		// game in one of its 3-game series and visits in the other, which keeps everyone
		// at exactly 41 home games.
		foreach (var conference in Enum.GetValues<Conference>())
		{
			var divisions = LeagueStructure.DivisionsIn(conference).ToList();
			for (int d1 = 0; d1 < divisions.Count; d1++)
			{
				for (int d2 = d1 + 1; d2 < divisions.Count; d2++)
				{
					var divisionA = teams.Where(t => t.Division == divisions[d1]).ToList();
					var divisionB = teams.Where(t => t.Division == divisions[d2]).OrderBy(_ => random.Next()).ToList();
					int n = divisionA.Count;

					for (int i = 0; i < n; i++)
					{
						for (int k = 0; k < n; k++)
						{
							var a = divisionA[i];
							var b = divisionB[k];
							if (k == i)
								AddSeries(a, b, 1, 2);           // 3 games, B hosts twice
							else if (k == (i + 1) % n)
								AddSeries(a, b, 2, 1);           // 3 games, A hosts twice
							else
								AddSeries(a, b, 2, 2);           // 4 games
						}
					}
				}
			}
		}

		return matchups;
	}

	// ---------------------------------------------------------------------
	// When games are played
	// ---------------------------------------------------------------------

	/// <summary>
	/// Walks the calendar day by day. Each day gets a random target number of games,
	/// centered on (games remaining / days remaining) so the season finishes on time.
	/// Games are ranked by how far behind pace their two teams are (plus randomness)
	/// and scheduled in that order until the target is hit, skipping any where a team
	/// is already playing that day or would be on an unneeded back-to-back.
	/// Anything left over at the end is slotted into the best open dates.
	/// </summary>
	private static List<Game> AssignDates(
		List<(Team Home, Team Away)> matchups,
		List<DateOnly> gameDays,
		IReadOnlyList<Team> teams,
		Random random)
	{
		var remaining = matchups.OrderBy(_ => random.Next()).ToList();
		var gamesPlayed = teams.ToDictionary(t => t, _ => 0);
		var backToBacks = teams.ToDictionary(t => t, _ => 0);
		var datesPlayed = teams.ToDictionary(t => t, _ => new HashSet<DateOnly>());
		var lastMeeting = new Dictionary<(Team, Team), DateOnly>();
		var games = new List<Game>(matchups.Count);

		(Team, Team) PairKey(Team a, Team b) =>
			string.CompareOrdinal(a.Abbreviation, b.Abbreviation) < 0 ? (a, b) : (b, a);

		void Schedule(DateOnly day, Team home, Team away)
		{
			games.Add(new Game(day, home, away));
			foreach (var team in new[] { home, away })
			{
				if (datesPlayed[team].Contains(day.AddDays(-1)))
					backToBacks[team]++;
				gamesPlayed[team]++;
				datesPlayed[team].Add(day);
			}
			lastMeeting[PairKey(home, away)] = day;
		}

		for (int dayIndex = 0; dayIndex < gameDays.Count && remaining.Count > 0; dayIndex++)
		{
			var day = gameDays[dayIndex];
			double expectedGames = GamesPerTeam * dayIndex / (double)gameDays.Count;
			double GamesBehind(Team team) => expectedGames - gamesPlayed[team];

			bool CanPlay(Team team)
			{
				if (!datesPlayed[team].Contains(day.AddDays(-1)))
					return true;
				// Back-to-back: only if the team needs it, hasn't had too many, and it wouldn't be 3 in 3 nights.
				return GamesBehind(team) >= BackToBackMinGamesBehind
					&& backToBacks[team] < MaxBackToBacksPerTeam
					&& !datesPlayed[team].Contains(day.AddDays(-2));
			}

			double Priority((Team Home, Team Away) m)
			{
				double priority = GamesBehind(m.Home) + GamesBehind(m.Away) + random.NextDouble() * PriorityNoise;
				if (lastMeeting.TryGetValue(PairKey(m.Home, m.Away), out var last)
					&& day.DayNumber - last.DayNumber < RematchCooldownDays)
					priority -= RematchPenalty;
				return priority;
			}

			int maxGamesToday = teams.Count / 2;
			int targetGames;
			if (dayIndex == 0)
			{
				targetGames = random.Next(MinOpeningNightGames, MaxOpeningNightGames + 1);
			}
			else
			{
				int daysLeft = gameDays.Count - dayIndex;
				double averageNeeded = remaining.Count / (double)daysLeft;
				targetGames = daysLeft == 1
					? maxGamesToday
					: (int)Math.Round(random.NextGaussian(averageNeeded, DailyGameCountStdDev));
				targetGames = Math.Clamp(targetGames, MinGamesPerDay, maxGamesToday);
			}

			var ranked = remaining
				.Select(m => (Matchup: m, Priority: Priority(m)))
				.OrderByDescending(x => x.Priority)
				.ToList();

			var playingToday = new HashSet<Team>();
			int scheduledToday = 0;
			foreach (var (matchup, _) in ranked)
			{
				if (scheduledToday >= targetGames)
					break;
				if (playingToday.Contains(matchup.Home) || playingToday.Contains(matchup.Away))
					continue;
				if (!CanPlay(matchup.Home) || !CanPlay(matchup.Away))
					continue;

				Schedule(day, matchup.Home, matchup.Away);
				playingToday.Add(matchup.Home);
				playingToday.Add(matchup.Away);
				remaining.Remove(matchup);
				scheduledToday++;
			}
		}

		// Building day by day can't always fit the last few pairings into the final days
		// (typically 15-40 games). Place each leftover on the open date that does the least
		// harm: never opening night, almost never a 3-in-3, otherwise fewest back-to-backs.
		foreach (var (home, away) in remaining)
		{
			int PlacementCost(DateOnly day)
			{
				int cost = day == gameDays[0] ? CostOpeningNight : 0;
				foreach (var team in new[] { home, away })
				{
					bool before1 = datesPlayed[team].Contains(day.AddDays(-1));
					bool before2 = datesPlayed[team].Contains(day.AddDays(-2));
					bool after1 = datesPlayed[team].Contains(day.AddDays(1));
					bool after2 = datesPlayed[team].Contains(day.AddDays(2));

					if (before1) cost += CostBackToBack;
					if (after1) cost += CostBackToBack;
					if ((before1 && before2) || (before1 && after1) || (after1 && after2))
						cost += CostThreeInThree;
				}
				return cost;
			}

			var open = gameDays
				.Where(d => !datesPlayed[home].Contains(d) && !datesPlayed[away].Contains(d))
				.Select(d => (Day: d, Cost: PlacementCost(d)))
				.ToList();

			DateOnly chosen;
			if (open.Count > 0)
			{
				int bestCost = open.Min(o => o.Cost);
				var best = open.Where(o => o.Cost == bestCost).ToList();
				chosen = best[random.Next(best.Count)].Day;
			}
			else
			{
				// Practically impossible (both teams would have to be booked every single day),
				// but never drop a game: tack it on after the final day.
				chosen = gameDays[^1].AddDays(1);
				while (datesPlayed[home].Contains(chosen) || datesPlayed[away].Contains(chosen))
					chosen = chosen.AddDays(1);
			}
			Schedule(chosen, home, away);
		}

		return games;
	}
}
