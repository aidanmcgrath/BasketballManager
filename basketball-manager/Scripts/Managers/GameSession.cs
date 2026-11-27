using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Holds state for the current game that needs to survive scene changes.</summary>
public static class GameSession
{
	/// <summary>The league for the current game, or null before a game has been started.</summary>
	public static League? League { get; private set; }

	private static Team? _selectedTeam;
	private static Coach? _coach;

	/// <summary>The team the user chose to manage.</summary>
	public static Team? SelectedTeam
	{
		get => _selectedTeam;
		set { _selectedTeam = value; SyncCoachPerks(); }
	}

	/// <summary>The user (head coach). Set on the coach creation screen.</summary>
	public static Coach? Coach
	{
		get => _coach;
		set { _coach = value; SyncCoachPerks(); }
	}

	/// <summary>XP the coach earned from the last game (or skip forward) played, for the results screens.</summary>
	public static List<XpAward> RecentXp { get; } = new();

	/// <summary>Levels the coach gained from the last game (or skip forward) played.</summary>
	public static int RecentLevelsGained { get; private set; }

	/// <summary>
	/// Puts the user in charge of their team (so their perks apply in games) and passes the Negotiator perk
	/// to the user's open contract talks. Every other team keeps its own (generated) head coach. Safe to call any time.
	/// </summary>
	public static void SyncCoachPerks()
	{
		if (League is { } league)
		{
			foreach (var team in league.Teams)
			{
				if (team == _selectedTeam && _coach is not null)
					team.HeadCoach = _coach;
				// A team the user no longer coaches (or one with nobody in charge) gets a new head coach.
				else if (team.HeadCoach is null || (team.HeadCoach == _coach && _coach is not null))
					team.HeadCoach = Coach.Generate(Random.Shared);
			}

			int negotiator = _coach?.PerkLevel(CoachPerk.Negotiator) ?? 0;
			if (league.Season.Offseason is { } offseason)
			{
				foreach (var talks in offseason.Negotiations.Concat(offseason.FreeAgentTalks))
					talks.NegotiatorLevel = negotiator;
			}
		}
	}

	/// <summary>The coach's Scout Master level (0-3), for showing draft prospects' ranges.</summary>
	public static int ScoutLevel => Coach?.PerkLevel(CoachPerk.ScoutMaster) ?? 0;

	/// <summary>Spends one of the coach's perk points. Returns false if it couldn't be spent.</summary>
	public static bool UpgradePerk(CoachPerk perk)
	{
		if (Coach is null || !Coach.Upgrade(perk))
			return false;
		SyncCoachPerks();
		return true;
	}

	/// <summary>Gives the coach XP (if there is one) and records it for the results screens.</summary>
	private static void AwardXp(int amount, string reason)
	{
		if (Coach is null || amount <= 0)
			return;
		RecentLevelsGained += Coach.AddExperience(amount);
		RecentXp.Add(new XpAward(amount, reason));
	}

	private static void ClearRecentXp()
	{
		RecentXp.Clear();
		RecentLevelsGained = 0;
	}

	/// <summary>
	/// After any game is played: if it was one of the user's, the coach gets XP and the players' morale
	/// moves (win/loss and playing time).
	/// </summary>
	private static void AfterGamePlayed(Game game, bool postseason)
	{
		if (SelectedTeam is not { } team || !game.Involves(team))
			return;
		Morale.AfterGame(game, team);
		AwardGameXp(game, postseason);
	}

	/// <summary>XP for one of the user's games (regular season or postseason).</summary>
	private static void AwardGameXp(Game game, bool postseason)
	{
		if (SelectedTeam is not { } team || !game.Involves(team) || game.Winner is not { } winner)
			return;
		bool won = winner == team;
		var opponent = game.OpponentOf(team);
		string result = postseason ? (won ? "Postseason win" : "Postseason loss") : (won ? "Win" : "Loss");
		string reason = $"{result} {(game.IsHome(team) ? "vs" : "@")} {opponent.Name}";
		int amount = postseason
			? (won ? CoachXp.PostseasonWin : CoachXp.PostseasonLoss)
			: (won ? CoachXp.RegularSeasonWin : CoachXp.RegularSeasonLoss);
		AwardXp(amount, reason);
	}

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
		_newCoachMorale = null;
		TradeDeadlineWeekReached = false;
		ClearRecentXp();
		return League;
	}

	/// <summary>The morale the chosen team had before the new-coach drop (undone if the user picks another team).</summary>
	private static (Team Team, Dictionary<Player, double> Before)? _newCoachMorale;

	/// <summary>
	/// The user picks their team for a new game. Its players don't want to play for a brand-new coach: morale
	/// drops to about 30% on average (see <see cref="Morale.ApplyNewCoach"/>).
	/// </summary>
	public static void ChooseTeamForNewGame(Team team)
	{
		if (_newCoachMorale is { } previous)
		{
			foreach (var (player, morale) in previous.Before)
				player.Morale = morale;
		}
		_newCoachMorale = (team, Morale.ApplyNewCoach(team, Random.Shared));
		SelectedTeam = team;
	}

	/// <summary>Replaces the current game with one loaded from a save slot.</summary>
	public static void LoadGame(int slot)
	{
		var loaded = SaveManager.Load(slot);
		League = loaded.League;
		SelectedTeam = loaded.UserTeam;
		Coach = loaded.Coach;
		SaveSlot = slot;
		TradeDeadlineWeekReached = false;
		ClearRecentXp();
		EnsurePlayoffsStarted();
		EnsureOffseasonStepStarted();
		// Saves from before in-season free agency have an empty pool during the season.
		if (RosterMoves.InSeasonSigningOpen(League))
			RosterMoves.TopUpFreeAgentPool(League, Random.Shared);
	}

	private static int NegotiatorLevel => Coach?.PerkLevel(CoachPerk.Negotiator) ?? 0;

	/// <summary>Releases one of the user's players (see <see cref="RosterMoves.Release"/>) and saves.</summary>
	public static void ReleasePlayer(Player player)
	{
		if (League is null || SelectedTeam is null)
			return;
		RosterMoves.Release(League, SelectedTeam, player, NegotiatorLevel);
		TradeManager.ClearCache();
		AutoSave();
	}

	/// <summary>AI teams' offers for one of the user's players (the same all day).</summary>
	public static List<TradeOffer> TradeOffersFor(Player player) =>
		League is null || SelectedTeam is null
			? new List<TradeOffer>()
			: TradeManager.OffersFor(League, SelectedTeam, player, Random.Shared);

	/// <summary>The owning team's answer when the user asks about one of its players (the same all day).</summary>
	public static TradeResponse AskAboutPlayer(Player player) =>
		TradeManager.AskAbout(League!, SelectedTeam!, player, Random.Shared);

	/// <summary>Makes a trade (see <see cref="TradeManager.Execute"/>) and saves.</summary>
	public static void ExecuteTrade(TradeOffer offer)
	{
		if (League is null || SelectedTeam is null)
			return;
		TradeManager.Execute(League, SelectedTeam, offer);
		AutoSave();
	}

	/// <summary>What a free agent would sign with the user's team for during the season.</summary>
	public static (int Years, decimal Salary) InSeasonAsk(Player player) => RosterMoves.InSeasonAsk(player, NegotiatorLevel);

	/// <summary>How the user's team would fit a free agent's in-season ask under the cap, or null if it can't.</summary>
	public static SigningMethod? InSeasonSigningMethod(Player player) =>
		SelectedTeam is null ? null : RosterMoves.HowToSign(SelectedTeam, player, NegotiatorLevel);

	/// <summary>Signs a free agent to the user's team during the season (see <see cref="RosterMoves.Sign"/>) and saves.</summary>
	public static void SignFreeAgent(Player player)
	{
		if (League is null || SelectedTeam is null)
			return;
		RosterMoves.Sign(League, SelectedTeam, player, NegotiatorLevel);
		TradeManager.ClearCache();
		AutoSave();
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
		var next = League.Season.UpcomingGameFor(SelectedTeam);
		return next is null ? new List<Player>() : Lineup.InjuredWithMinutes(SelectedTeam, next.Date);
	}

	/// <summary>True if the user's next game can be played (no injured player has minutes).</summary>
	public static bool CanSimulateNextGame =>
		League is not null && SelectedTeam is not null
		&& League.Season.UpcomingGameFor(SelectedTeam) is not null
		&& InjuredPlayersWithMinutes().Count == 0;

	/// <summary>
	/// Plays the user team's next game (see <see cref="SimulateNextGame(Random?)"/>) and reports
	/// the team's new injuries and recoveries. Returns null (and plays nothing) if the season is over
	/// or an injured player still has minutes.
	/// </summary>
	public static Game? SimulateNextGame(out InjuryReport report, Random? random = null)
	{
		ClearRecentXp();
		var tracker = StartInjuryTracking();
		var game = CanSimulateNextGame ? SimulateNextGame(random) : null;
		report = tracker.Finish(game is null ? Array.Empty<Game>() : new[] { game });
		return game;
	}

	/// <summary>
	/// Plays the user team's next game, along with every other league game up to that date.
	/// Then plays the rest of the league's games up to the day before the user's following game
	/// and moves the calendar to that day, so the league is always caught up to the current date.
	/// Works the same way for play-in and playoff games. Once the regular season ends, the playoffs are set up.
	/// </summary>
	/// <returns>The user's game that was just played, or null if they have no game to play.</returns>
	public static Game? SimulateNextGame(Random? random = null)
	{
		if (League is null || SelectedTeam is null)
			throw new InvalidOperationException("Start a game and pick a team before simulating.");

		var season = League.Season;
		var userGame = season.NextGameFor(SelectedTeam);
		if (userGame is null)
			return SimulateNextPlayoffGame(random);
		var dateBefore = season.CurrentDate;

		SimulateGamesThrough(season, userGame.Date, random);

		var nextUserGame = season.NextGameFor(SelectedTeam);
		if (nextUserGame is not null)
		{
			SimulateGamesThrough(season, nextUserGame.Date.AddDays(-1), random);
			season.CurrentDate = nextUserGame.Date;
		}
		else
		{
			// The user's regular season is over: finish the rest of the league's schedule too.
			SimulateGamesThrough(season, DateOnly.MaxValue, random);
			season.CurrentDate = season.Games.Count > 0 ? season.Games[^1].Date : userGame.Date;
			EnsurePlayoffsStarted(random);
		}

		NoteTradeDeadlineWeek(dateBefore);
		return userGame;
	}

	/// <summary>
	/// Set when the calendar moves into the trade deadline's week (the seven days ending on deadline day),
	/// so the hub can tell the user. The hub clears it once shown; Simulate to Trade Deadline clears it
	/// without a notice (the user went there on purpose).
	/// </summary>
	public static bool TradeDeadlineWeekReached { get; set; }

	/// <summary>Flags the deadline week if the calendar has just moved into it from before it.</summary>
	private static void NoteTradeDeadlineWeek(DateOnly dateBefore)
	{
		if (League is not { } league || !TradeManager.IsTradingOpen(league))
			return;
		var deadline = TradeManager.TradeDeadline(league.Season);
		var weekStart = deadline.AddDays(-6);
		var now = league.Season.CurrentDate;
		if (dateBefore < weekStart && now >= weekStart && now <= deadline)
			TradeDeadlineWeekReached = true;
	}

	// ---------------------------------------------------------------------
	// Playoffs
	// ---------------------------------------------------------------------

	/// <summary>
	/// Once every regular-season game is played, sets up the play-in and playoffs from the final standings,
	/// then plays any postseason games that come before the user's first one (e.g. a 1 seed waits for the play-in).
	/// </summary>
	public static void EnsurePlayoffsStarted(Random? random = null)
	{
		if (League is not { } league || !league.Season.IsRegularSeasonComplete || league.Season.Playoffs is not null)
			return;

		var playoffs = league.Season.Playoffs = Playoffs.Create(league.Season);
		// A top-6 finish clinches a playoff spot outright (seeds 7 and 8 are earned in the play-in).
		if (SelectedTeam is { } team && playoffs.SeedOf(team) is { } seed)
			AwardXp(CoachXp.PlayoffBerth, $"Clinched the {seed} seed");
		CatchUpPlayoffs(random);
	}

	/// <summary>
	/// Plays the user's next play-in or playoff game, plus every other postseason game through that day,
	/// then keeps the rest of the postseason caught up to the user's following game.
	/// </summary>
	private static Game? SimulateNextPlayoffGame(Random? random)
	{
		var season = League!.Season;
		if (season.Playoffs is not { } playoffs || playoffs.NextGameFor(SelectedTeam!) is not { } userGame)
			return null;

		SimulatePlayoffsThrough(playoffs, userGame.Date, random);
		season.CurrentDate = userGame.Date;
		CatchUpPlayoffs(random);
		return userGame;
	}

	/// <summary>
	/// While the user is still alive but their next game doesn't exist yet (their opponent is still being decided),
	/// plays other postseason games day by day. Then plays everything before the user's next game and moves the
	/// calendar to it.
	/// </summary>
	private static void CatchUpPlayoffs(Random? random)
	{
		var season = League!.Season;
		var team = SelectedTeam;
		if (season.Playoffs is not { } playoffs || team is null)
			return;

		while (playoffs.IsAlive(team) && playoffs.NextGameFor(team) is null)
		{
			if (!SimulateNextPlayoffDay(playoffs, random))
				break;
		}

		if (playoffs.NextGameFor(team) is { } next)
		{
			SimulatePlayoffsThrough(playoffs, next.Date.AddDays(-1), random);
			season.CurrentDate = next.Date;
		}
	}

	// ---------------------------------------------------------------------
	// Offseason
	// ---------------------------------------------------------------------

	/// <summary>
	/// Starts the offseason once a champion has been crowned. The season's awards and the retirements
	/// are decided right away (award counts are added to careers, retirees leave their rosters).
	/// </summary>
	public static void StartOffseason(Random? random = null)
	{
		if (League is not { } league || league.Season.Playoffs is not { IsComplete: true } || league.Season.Offseason is not null)
			return;

		var offseason = new Offseason();
		// Awards first, while every player is still on his team and rosters are as they finished the season.
		ClearRecentXp();
		offseason.Awards.AddRange(AwardCalculator.Calculate(league, SelectedTeam));
		foreach (var award in offseason.Awards.Where(a => a.XpEarned > 0))
			AwardXp(award.XpEarned, award.Type.IsCoachAward() ? "Coach of the Year"
				: award.Type.IsTeamAward() ? $"Your players on the {award.Type.DisplayName()}"
				: $"{award.WinnerName}: {award.Type.DisplayName()}");
		offseason.Retirements.AddRange(RetirementSimulator.Run(league, random ?? Random.Shared));
		league.Season.Offseason = offseason;
	}

	/// <summary>
	/// Marks the current offseason step as done (wrapping up anything it leaves behind) and moves on to the next one.
	/// </summary>
	public static void FinishOffseasonStage(Random? random = null)
	{
		if (League is not { } league || SelectedTeam is null || league.Season.Offseason is not { } offseason
			|| offseason.Stage >= OffseasonStage.NewSeason)
			return;

		random ??= Random.Shared;
		if (offseason.Stage == OffseasonStage.ContractExtensions)
		{
			EnsureOffseasonStepStarted(random);
			ContractManager.FinishExtensions(league, SelectedTeam, offseason, random);
		}
		else if (offseason.Stage == OffseasonStage.FreeAgency)
		{
			EnsureOffseasonStepStarted(random);
			FreeAgencyManager.Finish(league, SelectedTeam, offseason, random);
		}
		else if (offseason.Stage == OffseasonStage.Draft)
		{
			EnsureOffseasonStepStarted(random);
			DraftManager.Finish(league, offseason.Draft!, SelectedTeam, random);
		}

		offseason.Stage++;
		EnsureOffseasonStepStarted(random);
	}

	/// <summary>Finishes the offseason and starts the next season (new schedule, opening night).</summary>
	public static void StartNewSeason(Random? random = null)
	{
		if (League is not { } league || SelectedTeam is null || league.Season.Offseason is not { Stage: OffseasonStage.NewSeason })
			return;
		NewSeasonManager.Start(league, SelectedTeam, random ?? Random.Shared);
	}

	/// <summary>
	/// Sets up the Contract Extensions step the first time it's reached: the finished season comes off
	/// every contract, and talks open with the user's players whose deals are up.
	/// </summary>
	public static void EnsureOffseasonStepStarted(Random? random = null)
	{
		if (League is not { } league || SelectedTeam is null || league.Season.Offseason is not { } offseason)
			return;
		if (offseason.Stage == OffseasonStage.ContractExtensions && !offseason.ExtensionsStarted)
			ContractManager.BeginExtensions(league, SelectedTeam, offseason, random ?? Random.Shared);
		if (offseason.Stage == OffseasonStage.FreeAgency && !offseason.FreeAgencyStarted)
			FreeAgencyManager.Begin(league, offseason, random ?? Random.Shared);
		if (offseason.Stage == OffseasonStage.Progression && !offseason.ProgressionApplied)
		{
			var rookies = offseason.Draft?.Prospects.Select(p => p.Player).ToHashSet() ?? new HashSet<Player>();
			offseason.Progressions.AddRange(ProgressionSimulator.Run(league, SelectedTeam, rookies, random ?? Random.Shared));
			offseason.ProgressionApplied = true;
		}
		if (offseason.Stage == OffseasonStage.Draft)
		{
			// Teams picking before the user go right away, so the user arrives on the clock.
			EnsureDraftCreated(random);
			DraftManager.SimulateUntilUserPick(league, offseason.Draft!, SelectedTeam, random ?? Random.Shared);
		}
		// New contract talks pick up the coach's Negotiator perk.
		SyncCoachPerks();
	}

	/// <summary>
	/// Creates this year's draft class and pick order if it doesn't exist yet. It can be created before the
	/// Draft step so the user can preview the prospects (no picks are made until the Draft step itself).
	/// </summary>
	public static Draft? EnsureDraftCreated(Random? random = null)
	{
		if (League is not { } league || league.Season.Offseason is not { } offseason)
			return null;
		return offseason.Draft ??= DraftManager.Create(league, random ?? Random.Shared);
	}

	/// <summary>The user drafts a prospect, then the other teams pick until the user is on the clock again.</summary>
	public static void DraftProspect(DraftProspect prospect, Random? random = null)
	{
		if (League is not { } league || SelectedTeam is null || league.Season.Offseason?.Draft is not { } draft)
			return;
		DraftManager.UserPick(draft, SelectedTeam, prospect);
		DraftManager.SimulateUntilUserPick(league, draft, SelectedTeam, random ?? Random.Shared);
	}

	/// <summary>Signs one of the user's draft picks, releasing <paramref name="release"/> first if the roster is full.</summary>
	public static void SignDraftPick(DraftPick pick, Player? release)
	{
		if (League is { } league && SelectedTeam is { } team)
			DraftManager.SignPick(league, team, pick, release);
	}

	/// <summary>The user lets one of their draft picks go to free agency unsigned.</summary>
	public static void DeclineDraftPick(DraftPick pick)
	{
		if (League is { } league)
			DraftManager.DeclinePick(league, pick);
	}

	/// <summary>Plays every remaining postseason game, through the end of the Finals.</summary>
	public static void SimulateRestOfPlayoffs(Random? random = null)
	{
		if (League?.Season.Playoffs is not { } playoffs)
			return;
		while (SimulateNextPlayoffDay(playoffs, random)) { }
		if (playoffs.AllGames.Where(g => g.IsPlayed).Select(g => (DateOnly?)g.Date).Max() is { } last)
			League.Season.CurrentDate = last;
	}

	/// <summary>Plays all postseason games on or before <paramref name="lastDate"/>, including ones created along the way.</summary>
	private static void SimulatePlayoffsThrough(Playoffs playoffs, DateOnly lastDate, Random? random)
	{
		while (playoffs.UnplayedGames.FirstOrDefault() is { } next && next.Date <= lastDate)
			SimulateNextPlayoffDay(playoffs, random);
	}

	/// <summary>Plays every postseason game on the earliest day with games left. Returns false if there are none.</summary>
	private static bool SimulateNextPlayoffDay(Playoffs playoffs, Random? random)
	{
		if (playoffs.UnplayedGames.FirstOrDefault() is not { } first)
			return false;

		var team = SelectedTeam;
		int? seedBefore = team is null ? null : playoffs.SeedOf(team);
		var games = playoffs.UnplayedGames.Where(g => g.Date == first.Date).ToList();
		foreach (var game in games)
		{
			GameSimulator.Simulate(game, random);
			AfterGamePlayed(game, postseason: true);
		}
		// Postseason stats are kept out of the regular-season totals.
		playoffs.Advance();

		if (team is not null)
		{
			// Milestones: winning a play-in spot, and winning a series (the Finals = the championship).
			if (seedBefore is null && playoffs.SeedOf(team) is { } seed)
				AwardXp(CoachXp.PlayoffBerth, $"Clinched the {seed} seed");
			foreach (var game in games.Where(g => g.Involves(team)))
			{
				if (playoffs.SeriesOf(game) is { } series && series.Winner == team && series.Games[^1] == game)
				{
					AwardXp(CoachXp.SeriesWin(series.Round), series.Round == PlayoffRound.Finals
						? "Won the NBA Championship"
						: $"Won the {series.Round.DisplayName()}");
				}
			}
		}
		return true;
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
		ClearRecentXp();
		var tracker = StartInjuryTracking();
		var userGames = new List<Game>();
		bool autoAssigned = false;
		// The deadline-week notice depends on where the skip ends, not the days passed through on the way.
		var dateBefore = season.CurrentDate;
		bool deadlineNoticePending = TradeDeadlineWeekReached;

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

		if (season.UpcomingGameFor(team) is { } upcoming)
		{
			// Leave the rotation ready for the next game too, so the user isn't blocked when they return.
			AutoAssignIfNeeded(upcoming.Date);

			// (Once the playoffs have started, the calendar already sits on the user's next game.)
			var dayAfter = endDate.AddDays(1);
			if (season.Playoffs is null && dayAfter > season.CurrentDate)
				season.CurrentDate = dayAfter;
		}

		TradeDeadlineWeekReached = deadlineNoticePending;
		NoteTradeDeadlineWeek(dateBefore);
		return new SkipResult(userGames.Count, autoAssigned, tracker.Finish(userGames));
	}

	/// <summary>Remembers who is injured for the user's next game, so recoveries can be reported afterwards.</summary>
	private static InjuryTracker StartInjuryTracking()
	{
		var team = SelectedTeam!;
		var season = League!.Season;
		var date = season.UpcomingGameFor(team)?.Date ?? season.CurrentDate;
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
			var nextDate = _season.UpcomingGameFor(_team)?.Date ?? _season.CurrentDate;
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
			AfterGamePlayed(game, postseason: false);
		}
	}
}
