using System;
using System.Collections.Generic;
using System.Linq;

public enum PlayoffRound
{
	PlayIn,
	FirstRound,
	ConferenceSemifinals,
	ConferenceFinals,
	Finals,
}

public static class PlayoffRoundExtensions
{
	public static string DisplayName(this PlayoffRound round) => round switch
	{
		PlayoffRound.PlayIn => "Play-In Tournament",
		PlayoffRound.FirstRound => "First Round",
		PlayoffRound.ConferenceSemifinals => "Conference Semifinals",
		PlayoffRound.ConferenceFinals => "Conference Finals",
		PlayoffRound.Finals => "NBA Finals",
		_ => round.ToString(),
	};
}

public enum PlayInGameType
{
	/// <summary>7 seed hosts 8 seed. Winner is the 7 seed; loser gets another chance.</summary>
	SevenVsEight,

	/// <summary>9 seed hosts 10 seed. Loser is eliminated.</summary>
	NineVsTen,

	/// <summary>Loser of 7 vs 8 hosts the winner of 9 vs 10. Winner is the 8 seed; loser is eliminated.</summary>
	EighthSeed,
}

/// <summary>One play-in tournament game.</summary>
public class PlayInGame
{
	public Conference Conference { get; }
	public PlayInGameType Type { get; }
	public Game Game { get; }

	public PlayInGame(Conference conference, PlayInGameType type, Game game)
	{
		Conference = conference;
		Type = type;
		Game = game;
	}

	/// <summary>e.g. "7 vs 8".</summary>
	public string Title => Type switch
	{
		PlayInGameType.SevenVsEight => "7 vs 8",
		PlayInGameType.NineVsTen => "9 vs 10",
		_ => "8th Seed Game",
	};

	public Team? Loser => Game.Winner is null ? null : Game.OpponentOf(Game.Winner);
}

/// <summary>A best-of-seven playoff series.</summary>
public class PlayoffSeries
{
	public const int WinsNeeded = 4;

	/// <summary>Days from one game of a series to the next.</summary>
	public const int DaysBetweenGames = 2;

	/// <summary>2-2-1-1-1 format: the higher seed hosts games 1, 2, 5 and 7.</summary>
	private static readonly int[] HigherSeedHomeGames = { 1, 2, 5, 7 };

	public PlayoffRound Round { get; }

	/// <summary>The conference, or null for the NBA Finals.</summary>
	public Conference? Conference { get; }

	/// <summary>Position in the round's bracket (top to bottom), used to work out who meets whom next.</summary>
	public int Slot { get; }

	/// <summary>The team with home-court advantage.</summary>
	public Team HigherSeed { get; }
	public Team LowerSeed { get; }
	public DateOnly StartDate { get; }

	public List<Game> Games { get; } = new();

	public PlayoffSeries(PlayoffRound round, Conference? conference, int slot, Team higherSeed, Team lowerSeed, DateOnly startDate)
	{
		Round = round;
		Conference = conference;
		Slot = slot;
		HigherSeed = higherSeed;
		LowerSeed = lowerSeed;
		StartDate = startDate;
	}

	public bool Involves(Team team) => HigherSeed == team || LowerSeed == team;

	public int WinsFor(Team team) => Games.Count(g => g.IsPlayed && g.Winner == team);

	public Team? Winner =>
		WinsFor(HigherSeed) >= WinsNeeded ? HigherSeed :
		WinsFor(LowerSeed) >= WinsNeeded ? LowerSeed : null;

	public Team? Loser => Winner is null ? null : Winner == HigherSeed ? LowerSeed : HigherSeed;

	public bool IsComplete => Winner is not null;

	public DateOnly? LastPlayedDate => Games.Where(g => g.IsPlayed).Select(g => (DateOnly?)g.Date).LastOrDefault();

	/// <summary>1-based game number of <paramref name="game"/> in this series.</summary>
	public int GameNumber(Game game) => Games.IndexOf(game) + 1;

	/// <summary>Adds the next game once the previous one is played (and the series isn't over).</summary>
	public void ScheduleNextGame()
	{
		if (IsComplete || Games.Any(g => !g.IsPlayed))
			return;

		int number = Games.Count + 1;
		var date = StartDate.AddDays(DaysBetweenGames * (number - 1));
		bool higherSeedHome = HigherSeedHomeGames.Contains(number);
		Games.Add(higherSeedHome
			? new Game(date, HigherSeed, LowerSeed)
			: new Game(date, LowerSeed, HigherSeed));
	}

	/// <summary>e.g. "Celtics lead series 2-1", "Series tied 1-1", "Heat win series 4-2".</summary>
	public string StatusText
	{
		get
		{
			int high = WinsFor(HigherSeed), low = WinsFor(LowerSeed);
			if (Winner is { } winner)
				return $"{winner.Name} win series {Math.Max(high, low)}-{Math.Min(high, low)}";
			if (high == low)
				return high == 0 ? "Series begins" : $"Series tied {high}-{low}";
			var leader = high > low ? HigherSeed : LowerSeed;
			return $"{leader.Name} lead series {Math.Max(high, low)}-{Math.Min(high, low)}";
		}
	}
}

/// <summary>
/// The postseason, following the NBA format:
///   - Play-In Tournament (seeds 7-10 in each conference): 7 vs 8 (winner is the 7 seed),
///     9 vs 10 (loser is out), then the loser of 7 vs 8 hosts the winner of 9 vs 10 for the 8 seed.
///   - Four rounds of best-of-seven series with a fixed bracket: 1v8, 4v5, 3v6, 2v7 in the First Round,
///     then winners meet in the Conference Semifinals and Conference Finals, and the two conference
///     champions meet in the NBA Finals (home court to the better regular-season record).
///
/// Games are created as soon as their teams are known, so the bracket is fully determined by
/// the regular-season standings and the results played so far (which is how saves rebuild it).
/// </summary>
public class Playoffs
{
	public const int PlayoffSeeds = 6;
	public const int PlayInSeeds = 10;

	/// <summary>Days after the last regular-season game before the play-in starts.</summary>
	private const int DaysBeforePlayIn = 3;

	/// <summary>The 8th-seed game comes this many days after the first play-in games.</summary>
	private const int DaysToEighthSeedGame = 2;

	/// <summary>The First Round starts this many days after the first play-in games.</summary>
	private const int DaysToFirstRound = 4;

	/// <summary>Days between a team's last game of one round and their first of the next.</summary>
	private const int DaysBetweenRounds = 2;

	public DateOnly PlayInStart { get; }
	public DateOnly FirstRoundStart => PlayInStart.AddDays(DaysToFirstRound);

	public List<PlayInGame> PlayIn { get; } = new();
	public List<PlayoffSeries> Series { get; } = new();

	/// <summary>Teams 1-10 in each conference, best first (regular-season order).</summary>
	private readonly Dictionary<Conference, List<Team>> _qualifiers = new();

	/// <summary>Regular-season records, for home court in the Finals.</summary>
	private readonly Dictionary<Team, TeamRecord> _records = new();

	/// <summary>Seeds of teams in the playoffs proper (1-8). Seeds 7 and 8 are set by the play-in.</summary>
	private readonly Dictionary<Team, int> _seeds = new();

	private Playoffs(DateOnly playInStart)
	{
		PlayInStart = playInStart;
	}

	/// <summary>Sets up the play-in and the first-round series that are already known, from the final standings.</summary>
	public static Playoffs Create(Season season)
	{
		var lastGame = season.Games.Count > 0 ? season.Games[^1].Date : season.CurrentDate;
		var playoffs = new Playoffs(lastGame.AddDays(DaysBeforePlayIn));

		foreach (var conference in Enum.GetValues<Conference>())
		{
			var standings = season.Standings(conference);
			foreach (var record in standings)
				playoffs._records[record.Team] = record;

			var top = standings.Take(PlayInSeeds).Select(r => r.Team).ToList();
			playoffs._qualifiers[conference] = top;
			for (int i = 0; i < PlayoffSeeds && i < top.Count; i++)
				playoffs._seeds[top[i]] = i + 1;

			if (top.Count < PlayInSeeds)
				continue;

			// Play-in: 7 hosts 8 and 9 hosts 10.
			playoffs.PlayIn.Add(new PlayInGame(conference, PlayInGameType.SevenVsEight,
				new Game(playoffs.PlayInStart, top[6], top[7])));
			playoffs.PlayIn.Add(new PlayInGame(conference, PlayInGameType.NineVsTen,
				new Game(playoffs.PlayInStart, top[8], top[9])));

			// 4 vs 5 and 3 vs 6 don't depend on the play-in.
			playoffs.AddSeries(PlayoffRound.FirstRound, conference, 1, top[3], top[4], playoffs.FirstRoundStart);
			playoffs.AddSeries(PlayoffRound.FirstRound, conference, 2, top[2], top[5], playoffs.FirstRoundStart);
		}

		playoffs.Advance();
		return playoffs;
	}

	// ---------------------------------------------------------------------
	// Queries
	// ---------------------------------------------------------------------

	public IEnumerable<Game> AllGames => PlayIn.Select(p => p.Game).Concat(Series.SelectMany(s => s.Games));

	/// <summary>Games that have been scheduled but not played, earliest first.</summary>
	public IEnumerable<Game> UnplayedGames => AllGames.Where(g => !g.IsPlayed).OrderBy(g => g.Date);

	public Game? NextGameFor(Team team) => UnplayedGames.FirstOrDefault(g => g.Involves(team));

	public PlayoffSeries? Finals => Series.FirstOrDefault(s => s.Round == PlayoffRound.Finals);
	public Team? Champion => Finals?.Winner;
	public bool IsComplete => Champion is not null;

	/// <summary>The 10 postseason teams in a conference (seeds 1-6, then the play-in teams 7-10).</summary>
	public IReadOnlyList<Team> Qualifiers(Conference conference) => _qualifiers.GetValueOrDefault(conference) ?? new List<Team>();

	/// <summary>True if the team finished in the top 10 of its conference (playoffs or play-in).</summary>
	public bool Qualified(Team team) => Qualifiers(team.Conference).Contains(team);

	/// <summary>Playoff seed (1-8) once known, or null (play-in still to decide, or didn't make it).</summary>
	public int? SeedOf(Team team) => _seeds.TryGetValue(team, out int seed) ? seed : null;

	public PlayoffSeries? SeriesOf(Game game) => Series.FirstOrDefault(s => s.Games.Contains(game));
	public PlayInGame? PlayInGameOf(Game game) => PlayIn.FirstOrDefault(p => p.Game == game);

	public PlayInGame? PlayInGameOf(Conference conference, PlayInGameType type) =>
		PlayIn.FirstOrDefault(p => p.Conference == conference && p.Type == type);

	public PlayoffSeries? SeriesAt(PlayoffRound round, Conference? conference, int slot) =>
		Series.FirstOrDefault(s => s.Round == round && s.Conference == conference && s.Slot == slot);

	/// <summary>e.g. "Play-In Tournament · 7 vs 8" or "Conference Finals · Game 3".</summary>
	public string? Describe(Game game)
	{
		if (PlayInGameOf(game) is { } playIn)
			return $"{PlayoffRound.PlayIn.DisplayName()} · {playIn.Title}";
		if (SeriesOf(game) is { } series)
			return $"{series.Round.DisplayName()} · Game {series.GameNumber(game)}";
		return null;
	}

	/// <summary>How the team's postseason ended: the round and the team that knocked them out, or null if still alive / champion / never qualified.</summary>
	public (PlayoffRound Round, Team By)? EliminationOf(Team team)
	{
		foreach (var playIn in PlayIn.Where(p => p.Type != PlayInGameType.SevenVsEight && p.Loser == team))
			return (PlayoffRound.PlayIn, playIn.Game.Winner!);
		foreach (var series in Series.Where(s => s.Loser == team))
			return (series.Round, series.Winner!);
		return null;
	}

	/// <summary>True if the team qualified, hasn't been eliminated, and the playoffs aren't over.</summary>
	public bool IsAlive(Team team) => Qualified(team) && EliminationOf(team) is null && !IsComplete;

	// ---------------------------------------------------------------------
	// Progress
	// ---------------------------------------------------------------------

	/// <summary>
	/// Creates whatever games and series the latest results make possible: the 8th-seed play-in game,
	/// first-round series once seeds 7 and 8 are known, later rounds once both feeder series are done,
	/// and the next game of every series in progress. Safe to call any time.
	/// </summary>
	public void Advance()
	{
		foreach (var conference in Enum.GetValues<Conference>())
		{
			var top = Qualifiers(conference);
			if (top.Count < PlayInSeeds)
				continue;

			var sevenEight = PlayInGameOf(conference, PlayInGameType.SevenVsEight)!.Game;
			var nineTen = PlayInGameOf(conference, PlayInGameType.NineVsTen)!.Game;

			// Loser of 7 vs 8 hosts the winner of 9 vs 10 for the 8 seed.
			if (sevenEight.IsPlayed && nineTen.IsPlayed && PlayInGameOf(conference, PlayInGameType.EighthSeed) is null)
			{
				PlayIn.Add(new PlayInGame(conference, PlayInGameType.EighthSeed,
					new Game(PlayInStart.AddDays(DaysToEighthSeedGame), sevenEight.OpponentOf(sevenEight.Winner!), nineTen.Winner!)));
			}

			// 7 seed decided: 2 vs 7.
			if (sevenEight.Winner is { } seventh && SeriesAt(PlayoffRound.FirstRound, conference, 3) is null)
			{
				_seeds[seventh] = 7;
				AddSeries(PlayoffRound.FirstRound, conference, 3, top[1], seventh, FirstRoundStart);
			}

			// 8 seed decided: 1 vs 8.
			if (PlayInGameOf(conference, PlayInGameType.EighthSeed)?.Game.Winner is { } eighth
				&& SeriesAt(PlayoffRound.FirstRound, conference, 0) is null)
			{
				_seeds[eighth] = 8;
				AddSeries(PlayoffRound.FirstRound, conference, 0, top[0], eighth, FirstRoundStart);
			}

			// Winners of neighboring series meet in the next round.
			AdvanceRound(PlayoffRound.FirstRound, PlayoffRound.ConferenceSemifinals, conference, 2);
			AdvanceRound(PlayoffRound.ConferenceSemifinals, PlayoffRound.ConferenceFinals, conference, 1);
		}

		// Conference champions meet in the Finals.
		if (Finals is null
			&& SeriesAt(PlayoffRound.ConferenceFinals, Conference.Western, 0) is { IsComplete: true } west
			&& SeriesAt(PlayoffRound.ConferenceFinals, Conference.Eastern, 0) is { IsComplete: true } east)
		{
			AddSeries(PlayoffRound.Finals, null, 0, west.Winner!, east.Winner!, NextRoundStart(west, east));
		}

		foreach (var series in Series)
			series.ScheduleNextGame();
	}

	/// <summary>Creates each series in <paramref name="to"/> whose two feeder series in <paramref name="from"/> are done.</summary>
	private void AdvanceRound(PlayoffRound from, PlayoffRound to, Conference conference, int seriesInNextRound)
	{
		for (int slot = 0; slot < seriesInNextRound; slot++)
		{
			if (SeriesAt(to, conference, slot) is not null)
				continue;
			if (SeriesAt(from, conference, slot * 2) is not { IsComplete: true } upper
				|| SeriesAt(from, conference, slot * 2 + 1) is not { IsComplete: true } lower)
				continue;
			AddSeries(to, conference, slot, upper.Winner!, lower.Winner!, NextRoundStart(upper, lower));
		}
	}

	private static DateOnly NextRoundStart(PlayoffSeries a, PlayoffSeries b)
	{
		var last = a.LastPlayedDate!.Value > b.LastPlayedDate!.Value ? a.LastPlayedDate.Value : b.LastPlayedDate.Value;
		return last.AddDays(DaysBetweenRounds);
	}

	/// <summary>Adds a series, giving home court to the better seed (or, in the Finals, the better record).</summary>
	private void AddSeries(PlayoffRound round, Conference? conference, int slot, Team a, Team b, DateOnly start)
	{
		bool aIsHigher = round == PlayoffRound.Finals
			? CompareRecords(a, b) >= 0
			: (SeedOf(a) ?? 99) <= (SeedOf(b) ?? 99);
		var series = aIsHigher
			? new PlayoffSeries(round, conference, slot, a, b, start)
			: new PlayoffSeries(round, conference, slot, b, a, start);
		Series.Add(series);
		series.ScheduleNextGame();
	}

	/// <summary>Positive if <paramref name="a"/> had the better regular season (same tiebreakers as the standings).</summary>
	private int CompareRecords(Team a, Team b)
	{
		var ra = _records[a];
		var rb = _records[b];
		int result = ra.WinPct.CompareTo(rb.WinPct);
		if (result == 0) result = ra.Wins.CompareTo(rb.Wins);
		if (result == 0) result = ra.PointDifferentialPerGame.CompareTo(rb.PointDifferentialPerGame);
		if (result == 0) result = string.CompareOrdinal(rb.Team.FullName, ra.Team.FullName);
		return result;
	}
}
