using System;
using System.Linq;

/// <summary>Holds state for the current game that needs to survive scene changes.</summary>
public static class GameSession
{
	/// <summary>The league for the current game, or null before a game has been started.</summary>
	public static League? League { get; private set; }

	/// <summary>The team the user chose to manage.</summary>
	public static Team? SelectedTeam { get; set; }

	/// <summary>The user (head coach). Set on the coach creation screen.</summary>
	public static Coach? Coach { get; set; }

	/// <summary>
	/// The save slot this game autosaves to, or null if it isn't tied to a slot
	/// (e.g. a scene run on its own with F6 for testing).
	/// </summary>
	public static int? SaveSlot { get; private set; }

	/// <summary>Starts a new game: builds a fresh league with newly generated rosters.</summary>
	/// <param name="saveSlot">Slot the new game will autosave to (null = don't save).</param>
	public static League StartNewGame(int? saveSlot = null)
	{
		League = LeagueFactory.CreateNewLeague();
		SelectedTeam = null;
		Coach = null;
		SaveSlot = saveSlot;
		return League;
	}

	/// <summary>Replaces the current game with one loaded from a save slot.</summary>
	public static void LoadGame(int slot)
	{
		var loaded = SaveManager.Load(slot);
		League = loaded.League;
		SelectedTeam = loaded.UserTeam;
		Coach = loaded.Coach;
		SaveSlot = slot;
	}

	/// <summary>Saves the current game to its slot. Does nothing until the game is fully set up.</summary>
	public static void AutoSave()
	{
		if (SaveSlot is not { } slot || League is null || SelectedTeam is null || Coach is null)
			return;
		SaveManager.Save(slot, League, SelectedTeam, Coach);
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
			// The user's season is over: finish the rest of the league's schedule too.
			SimulateGamesThrough(season, DateOnly.MaxValue, random);
			season.CurrentDate = season.Games.Count > 0 ? season.Games[^1].Date : userGame.Date;
		}

		return userGame;
	}

	/// <summary>
	/// Plays every game (the user's and the rest of the league's) through <paramref name="endDate"/>,
	/// recording results, stats and injuries exactly as single-game simulation does.
	/// Afterwards the calendar sits on the user's next game day, or the day after
	/// <paramref name="endDate"/> if their next game is later than that.
	/// </summary>
	/// <returns>How many of the user team's games were played.</returns>
	public static int SimulateThrough(DateOnly endDate, Random? random = null)
	{
		if (League is null || SelectedTeam is null)
			throw new InvalidOperationException("Start a game and pick a team before simulating.");

		var season = League.Season;
		int userGamesPlayed = 0;

		while (season.NextGameFor(SelectedTeam) is { } next && next.Date <= endDate)
		{
			SimulateNextGame(random);
			userGamesPlayed++;
		}

		// The user may have no games in the last days of the period; the league still plays them.
		SimulateGamesThrough(season, endDate, random);

		if (season.NextGameFor(SelectedTeam) is not null)
		{
			var dayAfter = endDate.AddDays(1);
			if (dayAfter > season.CurrentDate)
				season.CurrentDate = dayAfter;
		}

		return userGamesPlayed;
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
