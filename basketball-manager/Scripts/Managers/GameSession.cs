using System;
using System.Linq;

/// <summary>Holds state for the current game that needs to survive scene changes.</summary>
public static class GameSession
{
	/// <summary>The league for the current game, or null before a game has been started.</summary>
	public static League? League { get; private set; }

	/// <summary>The team the user chose to manage.</summary>
	public static Team? SelectedTeam { get; set; }

	/// <summary>Starts a new game: builds a fresh league with newly generated rosters.</summary>
	public static League StartNewGame()
	{
		League = LeagueFactory.CreateNewLeague();
		SelectedTeam = null;
		return League;
	}

	/// <summary>
	/// Plays the user team's next game, along with every other league game up to that date.
	/// Then plays the rest of the league's games up to the day before the user's following game
	/// and moves the calendar to that day, so the league is always caught up to the current date.
	/// </summary>
	/// <returns>The user's game that was just played, or null if their season is already over.</returns>
	public static Game? SimulateNextGame(Random? random = null)
	{
		if (League is null || SelectedTeam is null)
			throw new InvalidOperationException("Start a game and pick a team before simulating.");

		var season = League.Season;
		var userGame = season.NextGameFor(SelectedTeam);
		if (userGame is null)
			return null;

		SimulateGamesThrough(season, userGame.Date, random);

		var nextUserGame = season.NextGameFor(SelectedTeam);
		if (nextUserGame is not null)
		{
			SimulateGamesThrough(season, nextUserGame.Date.AddDays(-1), random);
			season.CurrentDate = nextUserGame.Date;
		}
		else
		{
			season.CurrentDate = userGame.Date;
		}

		return userGame;
	}

	private static void SimulateGamesThrough(Season season, DateOnly lastDate, Random? random)
	{
		foreach (var game in season.Games.Where(g => !g.IsPlayed && g.Date <= lastDate))
		{
			GameSimulator.Simulate(game, random);
			season.RecordGameStats(game);
		}
	}
}
