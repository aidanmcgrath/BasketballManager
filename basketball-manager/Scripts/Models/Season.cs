using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One NBA season: its calendar position and the full league schedule.</summary>
public class Season
{
	/// <summary>Calendar year the season starts in, e.g. 2026 for the 2026-27 season.</summary>
	public int StartYear { get; }

	/// <summary>Today's date in the game world.</summary>
	public DateOnly CurrentDate { get; set; }

	/// <summary>Every game in the league this season, in date order.</summary>
	public IReadOnlyList<Game> Games { get; }

	/// <summary>e.g. "2026-27".</summary>
	public string DisplayName => $"{StartYear}-{(StartYear + 1) % 100:00}";

	private readonly Dictionary<Player, PlayerSeasonStats> _playerStats = new();

	/// <summary>Season stat totals for every player who has played this season (e.g. for league leaders).</summary>
	public IReadOnlyCollection<PlayerSeasonStats> AllPlayerStats => _playerStats.Values;

	/// <summary>A player's stats this season, or null if they haven't played yet.</summary>
	public PlayerSeasonStats? StatsFor(Player player) => _playerStats.GetValueOrDefault(player);

	/// <summary>Adds a played game's box scores to each player's season totals.</summary>
	public void RecordGameStats(Game game)
	{
		if (game.HomeStats is null || game.AwayStats is null)
			throw new InvalidOperationException("Can't record stats for a game that hasn't been played.");

		foreach (var line in game.HomeStats.Players.Concat(game.AwayStats.Players))
		{
			if (!_playerStats.TryGetValue(line.Player, out var totals))
			{
				totals = new PlayerSeasonStats(line.Player);
				_playerStats[line.Player] = totals;
			}
			totals.Add(line);
		}
	}

	public Season(int startYear, IEnumerable<Game> games, DateOnly startDate)
	{
		StartYear = startYear;
		Games = games.OrderBy(g => g.Date).ToList();
		CurrentDate = startDate;
	}

	/// <summary>A team's games in date order.</summary>
	public IEnumerable<Game> GamesFor(Team team) => Games.Where(g => g.Involves(team));

	/// <summary>The team's next unplayed regular-season game, or null if their regular season is over.</summary>
	public Game? NextGameFor(Team team) => GamesFor(team).FirstOrDefault(g => !g.IsPlayed);

	/// <summary>The postseason, or null until the regular season is over.</summary>
	public Playoffs? Playoffs { get; set; }

	public bool IsRegularSeasonComplete => Games.All(g => g.IsPlayed);

	/// <summary>The team's next game of any kind: regular season, then play-in or playoffs. Null if there is none (yet).</summary>
	public Game? UpcomingGameFor(Team team) => NextGameFor(team) ?? Playoffs?.NextGameFor(team);

	/// <summary>The offseason after this season's playoffs, or null until it begins.</summary>
	public Offseason? Offseason { get; set; }

	/// <summary>e.g. "2026-27 Regular Season", "2026-27 Playoffs" or "2026-27 Offseason".</summary>
	public string PhaseName =>
		Offseason is not null ? $"{DisplayName} Offseason" :
		Playoffs is null ? $"{DisplayName} Regular Season" : $"{DisplayName} Playoffs";

	/// <summary>A team's record from its played games this season.</summary>
	public TeamRecord RecordFor(Team team)
	{
		var record = new TeamRecord(team);
		foreach (var game in GamesFor(team).Where(g => g.IsPlayed))
			AddResult(record, game);
		return record;
	}

	/// <summary>
	/// Every team in a conference, best first. Ordered by win percentage, then wins,
	/// then point differential per game, then name (a simplified version of the NBA tiebreakers).
	/// </summary>
	public List<TeamRecord> Standings(Conference conference)
	{
		var records = new Dictionary<Team, TeamRecord>();
		foreach (var game in Games)
		{
			foreach (var team in new[] { game.HomeTeam, game.AwayTeam })
			{
				if (team.Conference != conference)
					continue;
				if (!records.TryGetValue(team, out var record))
					records[team] = record = new TeamRecord(team);
				if (game.IsPlayed)
					AddResult(record, game);
			}
		}

		return records.Values
			.OrderByDescending(r => r.WinPct)
			.ThenByDescending(r => r.Wins)
			.ThenByDescending(r => r.PointDifferentialPerGame)
			.ThenBy(r => r.Team.FullName)
			.ToList();
	}

	private static void AddResult(TeamRecord record, Game game)
	{
		int scored = game.ScoreFor(record.Team)!.Value;
		int allowed = game.ScoreFor(game.OpponentOf(record.Team))!.Value;
		if (scored > allowed) record.Wins++;
		else record.Losses++;
		record.PointsFor += scored;
		record.PointsAgainst += allowed;
	}
}
