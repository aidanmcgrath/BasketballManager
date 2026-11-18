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

	/// <summary>The team's next unplayed game, or null if their season is over.</summary>
	public Game? NextGameFor(Team team) => GamesFor(team).FirstOrDefault(g => !g.IsPlayed);
}
