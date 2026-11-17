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
