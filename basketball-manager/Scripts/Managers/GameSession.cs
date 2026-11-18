using System;
using System.Collections.Generic;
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
	/// Players on the user's team who are injured for their next game but still have minutes assigned.
	/// The next game can't be played until this is empty (the user must take them out of the rotation).
	/// </summary>
	public static List<Player> InjuredPlayersWithMinutes()
	{
		if (League is null || SelectedTeam is null)
			return new List<Player>();
		var next = League.Season.NextGameFor(SelectedTeam);
		return next is null ? new List<Player>() : Lineup.InjuredWithMinutes(SelectedTeam, next.Date);
	}

	/// <summary>True if the user's next game can be played (no injured player has minutes).</summary>
	public static bool CanSimulateNextGame =>
		League is not null && SelectedTeam is not null
		&& League.Season.NextGameFor(SelectedTeam) is not null
		&& InjuredPlayersWithMinutes().Count == 0;

	/// <summary>
	/// Plays the user team's next game (see <see cref="SimulateNextGame(Random?)"/>) and reports
	/// the team's new injuries and recoveries. Returns null (and plays nothing) if the season is over
	/// or an injured player still has minutes.
	/// </summary>
	public static Game? SimulateNextGame(out InjuryReport report, Random? random = null)
	{
		var tracker = StartInjuryTracking();
		var game = CanSimulateNextGame ? SimulateNextGame(random) : null;
		report = tracker.Finish(game is null ? Array.Empty<Game>() : new[] { game });
		return game;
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

	/// <summary>Outcome of skipping forward several games.</summary>
	/// <param name="GamesPlayed">How many of the user team's games were played.</param>
	/// <param name="RotationAutoAssigned">
	/// True if the user's minutes were re-assigned automatically because a player got hurt or came back.
	/// </param>
	/// <param name="Injuries">The user team's new injuries and recoveries.</param>
	public record SkipResult(int GamesPlayed, bool RotationAutoAssigned, InjuryReport Injuries);

	/// <summary>
	/// Plays every game (the user's and the rest of the league's) through <paramref name="endDate"/>,
	/// recording results, stats and injuries exactly as single-game simulation does.
	/// Afterwards the calendar sits on the user's next game day, or the day after
	/// <paramref name="endDate"/> if their next game is later than that.
	///
	/// The user isn't pulled out to make substitutions: before each of their games (and once more at
	/// the end, for the next game), if an injured player has minutes or a player has come back from
	/// injury, the rotation is re-done with Auto-assign.
	/// </summary>
	public static SkipResult SimulateThrough(DateOnly endDate, Random? random = null)
	{
		if (League is null || SelectedTeam is null)
			throw new InvalidOperationException("Start a game and pick a team before simulating.");

		var team = SelectedTeam;
		var season = League.Season;
		var tracker = StartInjuryTracking();
		var userGames = new List<Game>();
		bool autoAssigned = false;

		// Who was out for the previous game, to spot players coming back.
		var injuredLastGame = season.NextGameFor(team) is { } first
			? InjuryReport.InjuredOn(team, first.Date)
			: new HashSet<Player>();

		// Re-does the rotation for the game on `date` if someone is hurt with minutes or someone is back.
		void AutoAssignIfNeeded(DateOnly date)
		{
			var injuredNow = InjuryReport.InjuredOn(team, date);
			bool someoneBack = injuredLastGame.Any(p => !injuredNow.Contains(p));
			if (someoneBack || Lineup.InjuredWithMinutes(team, date).Count > 0)
			{
				Lineup.AssignDefaultMinutes(team, date);
				autoAssigned = true;
			}
			injuredLastGame = injuredNow;
		}

		while (season.NextGameFor(team) is { } next && next.Date <= endDate)
		{
			AutoAssignIfNeeded(next.Date);
			userGames.Add(SimulateNextGame(random)!);
		}

		// The user may have no games in the last days of the period; the league still plays them.
		SimulateGamesThrough(season, endDate, random);

		if (season.NextGameFor(team) is { } upcoming)
		{
			// Leave the rotation ready for the next game too, so the user isn't blocked when they return.
			AutoAssignIfNeeded(upcoming.Date);

			var dayAfter = endDate.AddDays(1);
			if (dayAfter > season.CurrentDate)
				season.CurrentDate = dayAfter;
		}

		return new SkipResult(userGames.Count, autoAssigned, tracker.Finish(userGames));
	}

	/// <summary>Remembers who is injured for the user's next game, so recoveries can be reported afterwards.</summary>
	private static InjuryTracker StartInjuryTracking()
	{
		var team = SelectedTeam!;
		var season = League!.Season;
		var date = season.NextGameFor(team)?.Date ?? season.CurrentDate;
		return new InjuryTracker(team, season, InjuryReport.InjuredOn(team, date));
	}

	private sealed class InjuryTracker
	{
		private readonly Team _team;
		private readonly Season _season;
		private readonly HashSet<Player> _injuredBefore;

		public InjuryTracker(Team team, Season season, HashSet<Player> injuredBefore)
		{
			_team = team;
			_season = season;
			_injuredBefore = injuredBefore;
		}

		/// <param name="userGames">The user's games that were played.</param>
		public InjuryReport Finish(IEnumerable<Game> userGames)
		{
			var nextDate = _season.NextGameFor(_team)?.Date ?? _season.CurrentDate;
			var report = new InjuryReport { NextGameDate = nextDate };

			report.NewInjuries.AddRange(userGames
				.SelectMany(g => g.Injuries)
				.Where(i => _team.Roster.Contains(i.Player)));

			var injuredNow = InjuryReport.InjuredOn(_team, nextDate);
			report.Recovered.AddRange(_injuredBefore.Where(p => !injuredNow.Contains(p)).OrderByDescending(p => p.Overall));
			return report;
		}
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
