using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>A quick description of a save slot, shown on the Load Game screen without loading the whole save.</summary>
public class SaveSummary
{
	public string CoachFirstName { get; set; } = "";
	public string CoachLastName { get; set; } = "";
	public string TeamName { get; set; } = "";
	public string TeamAbbreviation { get; set; } = "";
	public DateOnly CurrentDate { get; set; }
	public DateTime SavedAtUtc { get; set; }

	public string CoachFullName => $"{CoachFirstName} {CoachLastName}";
}

/// <summary>Everything restored from a save slot.</summary>
public record LoadedGame(League League, Team UserTeam, Coach Coach);

/// <summary>
/// Saves and loads games in numbered slots (1-5). Each slot is two files in the user data folder:
///   slotN.json         - the full game (rosters, ratings, minutes, injuries, strategies, every game and box score)
///   slotN.summary.json - name / team / date, so the Load Game screen opens instantly
/// Season stat totals aren't stored; they're rebuilt from the saved box scores on load.
/// </summary>
public static class SaveManager
{
	public const int SlotCount = 5;

	/// <summary>Bumped whenever the save format changes, so old saves can be migrated or rejected.</summary>
	private const int SaveVersion = 1;

	private static string? _savesDirectory;

	/// <summary>Folder holding the save files. Defaults to Godot's per-user data folder (user://saves).</summary>
	public static string SavesDirectory
	{
		get => _savesDirectory ??= Godot.ProjectSettings.GlobalizePath("user://saves");
		set => _savesDirectory = value;
	}

	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		Converters = { new JsonStringEnumConverter() },
	};

	private static string SavePath(int slot) => Path.Combine(SavesDirectory, $"slot{slot}.json");
	private static string SummaryPath(int slot) => Path.Combine(SavesDirectory, $"slot{slot}.summary.json");

	public static bool IsSlotUsed(int slot) => File.Exists(SavePath(slot));

	/// <summary>The lowest-numbered empty slot, or null if all are full.</summary>
	public static int? FirstFreeSlot() =>
		Enumerable.Range(1, SlotCount).Where(s => !IsSlotUsed(s)).Select(s => (int?)s).FirstOrDefault();

	/// <summary>The slot's summary, or null if the slot is empty or its summary can't be read.</summary>
	public static SaveSummary? GetSummary(int slot)
	{
		if (!IsSlotUsed(slot) || !File.Exists(SummaryPath(slot)))
			return null;
		try
		{
			return JsonSerializer.Deserialize<SaveSummary>(File.ReadAllText(SummaryPath(slot)), JsonOptions);
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static void Delete(int slot)
	{
		File.Delete(SavePath(slot));
		File.Delete(SummaryPath(slot));
	}

	// ---------------------------------------------------------------------
	// Save
	// ---------------------------------------------------------------------

	public static void Save(int slot, League league, Team userTeam, Coach coach)
	{
		Directory.CreateDirectory(SavesDirectory);

		var season = league.Season;
		var summary = new SaveSummary
		{
			CoachFirstName = coach.FirstName,
			CoachLastName = coach.LastName,
			TeamName = userTeam.FullName,
			TeamAbbreviation = userTeam.Abbreviation,
			CurrentDate = season.CurrentDate,
			SavedAtUtc = DateTime.UtcNow,
		};

		// Players are referenced from rosters, box scores and injuries, so give each one an ID.
		var playerIds = new Dictionary<Player, int>();
		foreach (var player in league.Teams.SelectMany(t => t.Roster))
			playerIds[player] = playerIds.Count + 1;
		// Retired players are off every roster but still appear in this season's box scores.
		var retirements = season.Offseason?.Retirements ?? new List<Retirement>();
		foreach (var retirement in retirements)
			playerIds.TryAdd(retirement.Player, playerIds.Count + 1);
		foreach (var player in league.FreeAgents)
			playerIds.TryAdd(player, playerIds.Count + 1);
		// Undrafted prospects aren't on a roster or (until the draft ends) in free agency.
		var draft = season.Offseason?.Draft;
		var unattachedProspects = draft?.Prospects.Select(p => p.Player).Where(p => !playerIds.ContainsKey(p)).ToList() ?? new List<Player>();
		foreach (var player in unattachedProspects)
			playerIds.TryAdd(player, playerIds.Count + 1);

		var file = new SaveFile
		{
			Version = SaveVersion,
			Coach = new CoachData
			{
				FirstName = coach.FirstName,
				LastName = coach.LastName,
				HasSeenPlayoffIntro = coach.HasSeenPlayoffIntro,
				HasSeenFreeAgencyTip = coach.HasSeenFreeAgencyTip ? true : null,
				HasSeenNewSeasonTalk = coach.HasSeenNewSeasonTalk ? true : null,
				HasSeenTradesTip = coach.HasSeenTradesTip ? true : null,
				TutorialStep = coach.TutorialStep,
				Experience = coach.Experience,
				Perks = coach.PerkLevels.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value),
				Awards = coach.Awards.Count == 0 ? null : new Dictionary<AwardType, int>(coach.Awards),
			},
			UserTeam = userTeam.Abbreviation,
			SeasonStartYear = season.StartYear,
			CurrentDate = season.CurrentDate,
			Teams = league.Teams.Select(team => new TeamData
			{
				Abbreviation = team.Abbreviation,
				OffensiveStrategy = team.OffensiveStrategy,
				DefensiveStrategy = team.DefensiveStrategy,
				Players = team.Roster.Select(p => ToData(p, playerIds[p])).ToList(),
				DeadMoney = team.DeadMoney.Count == 0 ? null : team.DeadMoney.Select(d => new DeadMoneyData
				{
					PlayerName = d.PlayerName,
					Salary = d.Salary,
					YearsRemaining = d.YearsRemaining,
				}).ToList(),
				MidLevelUsed = team.MidLevelUsed == 0 ? null : team.MidLevelUsed,
				// The user's own team is coached by the user (saved above).
				Coach = team == userTeam || team.HeadCoach is not { } aiCoach ? null : new CoachData
				{
					FirstName = aiCoach.FirstName,
					LastName = aiCoach.LastName,
					Awards = aiCoach.Awards.Count == 0 ? null : new Dictionary<AwardType, int>(aiCoach.Awards),
				},
			}).ToList(),
			Games = season.Games.Select(game => ToData(game, playerIds)).ToList(),
			// Only played postseason games are stored; the bracket is rebuilt from the standings and these results.
			PlayoffGames = season.Playoffs?.AllGames.Where(g => g.IsPlayed).Select(game => ToData(game, playerIds)).ToList(),
			FreeAgents = league.FreeAgents.Count == 0 ? null : league.FreeAgents.Select(p => ToData(p, playerIds[p])).ToList(),
			TradedPicks = league.TradedPicks.Count == 0 ? null : league.TradedPicks.Select(kv => new TradedPickData
			{
				Year = kv.Key.Year,
				Round = kv.Key.Round,
				Original = kv.Key.OriginalTeam.Abbreviation,
				Owner = kv.Value.Abbreviation,
			}).ToList(),
			Offseason = season.Offseason is not { } offseason ? null : new OffseasonData
			{
				Stage = offseason.Stage,
				Awards = offseason.Awards.Count == 0 ? null : offseason.Awards,
				ExtensionsStarted = offseason.ExtensionsStarted,
				Negotiations = offseason.Negotiations.Select(n => ToData(n, playerIds)).ToList(),
				FreeAgencyStarted = offseason.FreeAgencyStarted,
				FreeAgentTalks = offseason.FreeAgentTalks.Select(n => ToData(n, playerIds)).ToList(),
				ProgressionApplied = offseason.ProgressionApplied,
				Progressions = offseason.Progressions.Where(p => playerIds.ContainsKey(p.Player)).Select(p => new ProgressionData
				{
					PlayerId = playerIds[p.Player],
					OldAge = p.OldAge,
					OldOverall = p.OldOverall,
					OldRatings = p.OldRatings,
				}).ToList(),
				Draft = draft is null ? null : new DraftData
				{
					Year = draft.Year,
					ProspectPlayers = unattachedProspects.Select(p => ToData(p, playerIds[p])).ToList(),
					Prospects = draft.Prospects.Select(p => new ProspectData
					{
						PlayerId = playerIds[p.Player],
						EstimatedOverall = p.EstimatedOverall,
						ProjectedPick = p.ProjectedPick,
						RangeLow = p.RangeLow,
						RangeHigh = p.RangeHigh,
					}).ToList(),
					Picks = draft.Picks.Select(p => new PickData
					{
						Team = p.Team.Abbreviation,
						Via = p.Via?.Abbreviation,
						SelectionPlayerId = p.Selection is null ? null : playerIds[p.Selection.Player],
						Skipped = p.Skipped,
						Signed = p.Signed,
					}).ToList(),
				},
				RetiredPlayers = retirements.Select(r => ToData(r.Player, playerIds[r.Player])).ToList(),
				Retirements = retirements.Select(r => new RetirementData
				{
					PlayerId = playerIds[r.Player],
					Team = r.Team.Abbreviation,
					Age = r.Age,
					Overall = r.Overall,
					Career = r.Career,
					InjuryReason = r.InjuryReason,
				}).ToList(),
			},
		};

		WriteAtomically(SavePath(slot), JsonSerializer.Serialize(file, JsonOptions));
		WriteAtomically(SummaryPath(slot), JsonSerializer.Serialize(summary, JsonOptions));
	}

	/// <summary>Writes to a temp file and then swaps it in, so a crash mid-save can't corrupt the existing save.</summary>
	private static void WriteAtomically(string path, string contents)
	{
		string temp = path + ".tmp";
		File.WriteAllText(temp, contents);
		File.Move(temp, path, overwrite: true);
	}

	private static GameData ToData(Game game, Dictionary<Player, int> playerIds) => new()
	{
		Date = game.Date,
		Home = game.HomeTeam.Abbreviation,
		Away = game.AwayTeam.Abbreviation,
		OvertimePeriods = game.OvertimePeriods,
		HomeLines = game.HomeStats?.Players.Select(l => ToData(l, playerIds)).ToList(),
		AwayLines = game.AwayStats?.Players.Select(l => ToData(l, playerIds)).ToList(),
		Injuries = game.Injuries.Count == 0 ? null : game.Injuries.Select(i => ToData(i, playerIds[i.Player])).ToList(),
	};

	private static NegotiationData ToData(ContractNegotiation n, Dictionary<Player, int> playerIds) => new()
	{
		PlayerId = playerIds[n.Player],
		AskingYears = n.AskingYears,
		OriginalAskingSalary = n.OriginalAskingSalary,
		AskingSalary = n.AskingSalary,
		MinimumSalary = n.MinimumSalary,
		OffersMade = n.OffersMade,
		Status = n.Status,
		SignedYears = n.SignedYears,
		SignedSalary = n.SignedSalary,
		LastReaction = n.LastReaction,
		LastResponse = n.LastResponse,
		IsFreeAgent = n.IsFreeAgent,
		SignedWith = n.SignedWith?.Abbreviation,
	};

	private static PlayerData ToData(Player p, int id) => new()
	{
		Id = id,
		FirstName = p.FirstName,
		LastName = p.LastName,
		Position = p.Position,
		HeightInches = p.HeightInches,
		WeightPounds = p.WeightPounds,
		Age = p.Age,
		YearsOfExperience = p.YearsOfExperience,
		Salary = p.Salary,
		ContractYearsRemaining = p.ContractYearsRemaining,
		AssignedMinutes = p.AssignedMinutes,
		Morale = p.Morale,
		Ratings =Enum.GetValues<RatingType>().Select(r => p.Ratings.Get(r)).ToArray(),
		Career = p.CareerHistory,
		Injury = p.Injury is null ? null : ToData(p.Injury, id),
	};

	private static InjuryData ToData(Injury injury, int playerId) => new()
	{
		PlayerId = playerId,
		Type = injury.Type.Name,
		StartDate = injury.StartDate,
		ReturnDate = injury.ReturnDate,
	};

	/// <summary>Box score line as a compact array: player ID, minutes, then each stat in a fixed order.</summary>
	private static int[] ToData(PlayerGameStats l, Dictionary<Player, int> ids) => new[]
	{
		ids[l.Player], l.Minutes,
		l.TwoPointersMade, l.TwoPointersAttempted, l.ThreePointersMade, l.ThreePointersAttempted,
		l.FreeThrowsMade, l.FreeThrowsAttempted, l.OffensiveRebounds, l.DefensiveRebounds,
		l.Assists, l.Steals, l.Blocks, l.Turnovers,
	};

	// ---------------------------------------------------------------------
	// Load
	// ---------------------------------------------------------------------

	public static LoadedGame Load(int slot)
	{
		var file = JsonSerializer.Deserialize<SaveFile>(File.ReadAllText(SavePath(slot)), JsonOptions)
			?? throw new InvalidDataException($"Save slot {slot} is empty or unreadable.");
		if (file.Version != SaveVersion)
			throw new InvalidDataException($"Save slot {slot} uses save format {file.Version}; this version of the game reads format {SaveVersion}.");

		// Team names, colors and divisions come from the game itself; the save holds what changes.
		var teams = LeagueFactory.CreateNbaTeams().ToDictionary(t => t.Abbreviation);
		var players = new Dictionary<int, Player>();

		foreach (var teamData in file.Teams)
		{
			var team = teams[teamData.Abbreviation];
			team.OffensiveStrategy = teamData.OffensiveStrategy;
			team.DefensiveStrategy = teamData.DefensiveStrategy;
			team.MidLevelUsed = teamData.MidLevelUsed ?? 0;
			foreach (var dead in teamData.DeadMoney ?? new List<DeadMoneyData>())
				team.DeadMoney.Add(new DeadContract(dead.PlayerName, dead.Salary, dead.YearsRemaining));
			// AI head coaches (saves from before coaches existed get new ones; the user's team gets the user).
			if (teamData.Coach is { } coachData)
			{
				var aiCoach = new Coach(coachData.FirstName, coachData.LastName) { TutorialStep = TutorialStep.Done };
				aiCoach.Restore(0, null, coachData.Awards);
				team.HeadCoach = aiCoach;
			}
			else if (teamData.Abbreviation != file.UserTeam)
				team.HeadCoach = Coach.Generate(Random.Shared);
			foreach (var playerData in teamData.Players)
			{
				var player = FromData(playerData);
				players[playerData.Id] = player;
				team.Roster.Add(player);
			}
		}

		// Retired players aren't on a roster, but box scores from this season still refer to them.
		foreach (var playerData in file.Offseason?.RetiredPlayers ?? new List<PlayerData>())
			players[playerData.Id] = FromData(playerData);
		var freeAgents = new List<Player>();
		foreach (var playerData in file.FreeAgents ?? new List<PlayerData>())
		{
			var player = FromData(playerData);
			players[playerData.Id] = player;
			freeAgents.Add(player);
		}

		var games = new List<Game>(file.Games.Count);
		foreach (var gameData in file.Games)
		{
			var game = new Game(gameData.Date, teams[gameData.Home], teams[gameData.Away]);
			ApplyResult(game, gameData, players);
			games.Add(game);
		}

		var season = new Season(file.SeasonStartYear, games, file.CurrentDate);
		foreach (var game in season.Games.Where(g => g.IsPlayed))
			season.RecordGameStats(game);

		if (file.PlayoffGames is not null && season.IsRegularSeasonComplete)
			season.Playoffs = RebuildPlayoffs(season, file.PlayoffGames, players);

		if (file.Offseason is { } offseasonData)
		{
			var offseason = new Offseason
			{
				Stage = offseasonData.Stage,
				ExtensionsStarted = offseasonData.ExtensionsStarted,
				FreeAgencyStarted = offseasonData.FreeAgencyStarted,
			};
			offseason.Awards.AddRange(offseasonData.Awards ?? new List<AwardResult>());
			ContractNegotiation Restore(NegotiationData n) => ContractNegotiation.Restore(players[n.PlayerId], n.AskingYears,
				n.OriginalAskingSalary, n.AskingSalary, n.MinimumSalary, n.OffersMade, n.Status, n.SignedYears, n.SignedSalary,
				n.LastReaction, n.LastResponse, n.IsFreeAgent, n.SignedWith is null ? null : teams[n.SignedWith]);
			offseason.Negotiations.AddRange(offseasonData.Negotiations.Select(Restore));
			offseason.FreeAgentTalks.AddRange(offseasonData.FreeAgentTalks.Select(Restore));
			offseason.ProgressionApplied = offseasonData.ProgressionApplied;
			offseason.Progressions.AddRange(offseasonData.Progressions
				.Where(p => players.ContainsKey(p.PlayerId))
				.Select(p => new PlayerProgression(players[p.PlayerId], p.OldAge, p.OldOverall, p.OldRatings)));

			if (offseasonData.Draft is { } draftData)
			{
				foreach (var playerData in draftData.ProspectPlayers)
					players[playerData.Id] = FromData(playerData);
				var draft = new Draft(draftData.Year);
				var prospects = new Dictionary<int, DraftProspect>();
				foreach (var p in draftData.Prospects)
				{
					var prospect = new DraftProspect(players[p.PlayerId], p.EstimatedOverall)
					{
						ProjectedPick = p.ProjectedPick,
						RangeLow = p.RangeLow,
						RangeHigh = p.RangeHigh,
					};
					prospects[p.PlayerId] = prospect;
					draft.Prospects.Add(prospect);
				}
				for (int i = 0; i < draftData.Picks.Count; i++)
				{
					var p = draftData.Picks[i];
					var pickTeam = teams[p.Team];
					var selection = p.SelectionPlayerId is { } id ? prospects[id] : null;
					draft.Picks.Add(new DraftPick(i + 1, i / 30 + 1, i % 30 + 1, pickTeam)
					{
						Via = p.Via is null ? null : teams[p.Via],
						Selection = selection,
						Skipped = p.Skipped,
						// Older saves didn't record this: a drafted player already on the team was signed.
						Signed = p.Signed ?? (selection is not null && pickTeam.Roster.Contains(selection.Player) ? true : null),
					});
				}
				offseason.Draft = draft;
			}
			foreach (var r in offseasonData.Retirements)
				offseason.Retirements.Add(new Retirement(players[r.PlayerId], teams[r.Team], r.Age, r.Overall, r.Career, r.InjuryReason));
			season.Offseason = offseason;
		}

		var league = new League(teams.Values.ToList(), season);
		league.FreeAgents.AddRange(freeAgents);
		foreach (var traded in file.TradedPicks ?? new List<TradedPickData>())
			league.SetPickOwner(new FuturePick(traded.Year, traded.Round, teams[traded.Original]), teams[traded.Owner]);
		var coach = new Coach(file.Coach.FirstName, file.Coach.LastName)
		{
			HasSeenPlayoffIntro = file.Coach.HasSeenPlayoffIntro,
			HasSeenFreeAgencyTip = file.Coach.HasSeenFreeAgencyTip ?? false,
			HasSeenTradesTip = file.Coach.HasSeenTradesTip ?? false,
			// Older saves didn't record it: anyone past their first season has already had the talk.
			HasSeenNewSeasonTalk = file.Coach.HasSeenNewSeasonTalk ?? file.SeasonStartYear > LeagueFactory.FirstSeasonStartYear,
			// Saves from before the tour existed have already played past it.
			TutorialStep = file.Coach.TutorialStep ?? TutorialStep.Done,
		};
		coach.Restore(file.Coach.Experience, file.Coach.Perks, file.Coach.Awards);
		return new LoadedGame(league, teams[file.UserTeam], coach);
	}

	/// <summary>Stores a saved result (box scores and injuries) on a game, if it was played.</summary>
	private static void ApplyResult(Game game, GameData data, Dictionary<int, Player> players)
	{
		if (data.HomeLines is not null && data.AwayLines is not null)
		{
			game.RecordResult(
				new TeamGameStats(game.HomeTeam, data.HomeLines.Select(l => FromData(l, players)).ToList()),
				new TeamGameStats(game.AwayTeam, data.AwayLines.Select(l => FromData(l, players)).ToList()),
				data.OvertimePeriods);
		}
		if (data.Injuries is not null)
			game.Injuries.AddRange(data.Injuries.Select(i => FromData(i, players[i.PlayerId])));
	}

	/// <summary>
	/// Recreates the postseason from the final standings, then replays the saved results in order:
	/// each scheduled game is matched to its saved result, which unlocks the next games, and so on.
	/// </summary>
	private static Playoffs RebuildPlayoffs(Season season, List<GameData> saved, Dictionary<int, Player> players)
	{
		var playoffs = Playoffs.Create(season);
		var remaining = saved.ToList();

		bool progress = true;
		while (progress && remaining.Count > 0)
		{
			progress = false;
			foreach (var game in playoffs.UnplayedGames.ToList())
			{
				var data = remaining.FirstOrDefault(d => d.Date == game.Date
					&& d.Home == game.HomeTeam.Abbreviation && d.Away == game.AwayTeam.Abbreviation);
				if (data is null)
					continue;
				ApplyResult(game, data, players);
				remaining.Remove(data);
				progress = true;
			}
			playoffs.Advance();
		}
		return playoffs;
	}

	private static Player FromData(PlayerData d)
	{
		var player = new Player(d.FirstName, d.LastName, d.Position, d.HeightInches, d.WeightPounds)
		{
			Age = d.Age,
			YearsOfExperience = d.YearsOfExperience,
			Salary = d.Salary,
			ContractYearsRemaining = d.ContractYearsRemaining,
			AssignedMinutes = d.AssignedMinutes,
			// Saves from before morale: everyone's neutral.
			Morale = d.Morale ?? global::Morale.Neutral,
			CareerHistory = d.Career ?? new CareerStats(),
		};
		var ratingTypes = Enum.GetValues<RatingType>();
		for (int i = 0; i < ratingTypes.Length && i < d.Ratings.Length; i++)
			player.Ratings.Set(ratingTypes[i], d.Ratings[i]);
		if (d.Injury is not null)
			player.Injury = FromData(d.Injury, player);
		return player;
	}

	private static Injury FromData(InjuryData d, Player player)
	{
		var type = InjuryCatalog.All.FirstOrDefault(t => t.Name == d.Type) ?? InjuryCatalog.All[0];
		return new Injury(player, type, d.StartDate, d.ReturnDate);
	}

	private static PlayerGameStats FromData(int[] l, Dictionary<int, Player> players) => new(players[l[0]])
	{
		Minutes = l[1],
		TwoPointersMade = l[2], TwoPointersAttempted = l[3],
		ThreePointersMade = l[4], ThreePointersAttempted = l[5],
		FreeThrowsMade = l[6], FreeThrowsAttempted = l[7],
		OffensiveRebounds = l[8], DefensiveRebounds = l[9],
		Assists = l[10], Steals = l[11], Blocks = l[12], Turnovers = l[13],
	};

	// ---------------------------------------------------------------------
	// File format (plain data objects written as JSON)
	// ---------------------------------------------------------------------

	private class SaveFile
	{
		public int Version { get; set; }
		public CoachData Coach { get; set; } = new();
		public string UserTeam { get; set; } = "";
		public int SeasonStartYear { get; set; }
		public DateOnly CurrentDate { get; set; }
		public List<TeamData> Teams { get; set; } = new();
		public List<GameData> Games { get; set; } = new();

		/// <summary>Played play-in and playoff games, or null before the postseason (older saves don't have it).</summary>
		public List<GameData>? PlayoffGames { get; set; }

		/// <summary>The offseason so far, or null before it starts.</summary>
		public OffseasonData? Offseason { get; set; }

		/// <summary>Players without a team, or null if there are none.</summary>
		public List<PlayerData>? FreeAgents { get; set; }

		/// <summary>Future draft picks that have changed hands, or null if none (and in older saves).</summary>
		public List<TradedPickData>? TradedPicks { get; set; }
	}

	private class TradedPickData
	{
		public int Year { get; set; }
		public int Round { get; set; }
		public string Original { get; set; } = "";
		public string Owner { get; set; } = "";
	}

	private class OffseasonData
	{
		public OffseasonStage Stage { get; set; }

		/// <summary>The season's award winners, or null (none decided, or a save from before awards).</summary>
		public List<AwardResult>? Awards { get; set; }

		public bool ExtensionsStarted { get; set; }
		public List<NegotiationData> Negotiations { get; set; } = new();
		public bool FreeAgencyStarted { get; set; }
		public List<NegotiationData> FreeAgentTalks { get; set; } = new();
		public List<PlayerData> RetiredPlayers { get; set; } = new();
		public List<RetirementData> Retirements { get; set; } = new();
		public DraftData? Draft { get; set; }
		public bool ProgressionApplied { get; set; }
		public List<ProgressionData> Progressions { get; set; } = new();
	}

	private class ProgressionData
	{
		public int PlayerId { get; set; }
		public int OldAge { get; set; }
		public int OldOverall { get; set; }
		public int[] OldRatings { get; set; } = Array.Empty<int>();
	}

	private class DraftData
	{
		public int Year { get; set; }

		/// <summary>Prospects who aren't on a roster or in free agency (so aren't saved anywhere else).</summary>
		public List<PlayerData> ProspectPlayers { get; set; } = new();
		public List<ProspectData> Prospects { get; set; } = new();
		public List<PickData> Picks { get; set; } = new();
	}

	private class ProspectData
	{
		public int PlayerId { get; set; }
		public double EstimatedOverall { get; set; }
		public int ProjectedPick { get; set; }
		public int RangeLow { get; set; }
		public int RangeHigh { get; set; }
	}

	private class PickData
	{
		public string Team { get; set; } = "";

		/// <summary>The original team of a traded pick, or null.</summary>
		public string? Via { get; set; }
		public int? SelectionPlayerId { get; set; }
		public bool Skipped { get; set; }
		public bool? Signed { get; set; }
	}

	private class NegotiationData
	{
		public int PlayerId { get; set; }
		public int AskingYears { get; set; }
		public decimal OriginalAskingSalary { get; set; }
		public decimal AskingSalary { get; set; }
		public decimal MinimumSalary { get; set; }
		public int OffersMade { get; set; }
		public NegotiationStatus Status { get; set; }
		public int? SignedYears { get; set; }
		public decimal? SignedSalary { get; set; }
		public OfferReaction? LastReaction { get; set; }
		public string? LastResponse { get; set; }
		public bool IsFreeAgent { get; set; }
		public string? SignedWith { get; set; }
	}

	private class RetirementData
	{
		public int PlayerId { get; set; }
		public string Team { get; set; } = "";
		public int Age { get; set; }
		public int Overall { get; set; }
		public CareerStats Career { get; set; } = new();
		public string? InjuryReason { get; set; }
	}

	private class CoachData
	{
		public string FirstName { get; set; } = "";
		public string LastName { get; set; } = "";
		public bool HasSeenPlayoffIntro { get; set; }

		/// <summary>True once the new-season talk has been shown, or null (not yet, or an older save).</summary>
		public bool? HasSeenNewSeasonTalk { get; set; }

		/// <summary>True once the Trades screen tip has been shown, or null (not yet, or an older save).</summary>
		public bool? HasSeenTradesTip { get; set; }

		/// <summary>True once the in-season free agency tip has been shown, or null (not yet, or an older save).</summary>
		public bool? HasSeenFreeAgencyTip { get; set; }

		/// <summary>First-game tour progress, or null in older saves (treated as finished).</summary>
		public TutorialStep? TutorialStep { get; set; }

		/// <summary>Career XP (older saves don't have it: the coach starts at level 1).</summary>
		public int Experience { get; set; }

		/// <summary>Perk levels above 0, or null in older saves.</summary>
		public Dictionary<CoachPerk, int>? Perks { get; set; }

		/// <summary>Awards won over the coach's career, or null if none.</summary>
		public Dictionary<AwardType, int>? Awards { get; set; }
	}

	private class TeamData
	{
		public string Abbreviation { get; set; } = "";
		public OffensiveStrategy OffensiveStrategy { get; set; }
		public DefensiveStrategy DefensiveStrategy { get; set; }
		public List<PlayerData> Players { get; set; } = new();

		/// <summary>The team's head coach (AI teams only), or null for the user's team and older saves.</summary>
		public CoachData? Coach { get; set; }

		/// <summary>Released players' salaries still on the cap, or null if none (and in older saves).</summary>
		public List<DeadMoneyData>? DeadMoney { get; set; }

		/// <summary>Mid-Level Exception used this cap year, or null if none.</summary>
		public decimal? MidLevelUsed { get; set; }
	}

	private class DeadMoneyData
	{
		public string PlayerName { get; set; } = "";
		public decimal Salary { get; set; }
		public int YearsRemaining { get; set; }
	}

	private class PlayerData
	{
		public int Id { get; set; }
		public string FirstName { get; set; } = "";
		public string LastName { get; set; } = "";
		public Position Position { get; set; }
		public int HeightInches { get; set; }
		public int WeightPounds { get; set; }
		public int Age { get; set; }
		public int YearsOfExperience { get; set; }
		public decimal Salary { get; set; }
		public int ContractYearsRemaining { get; set; }
		public int AssignedMinutes { get; set; }

		/// <summary>Morale 0-100, or null in saves from before morale (treated as neutral, 60).</summary>
		public double? Morale { get; set; }
		public int[] Ratings { get; set; } = Array.Empty<int>();
		public InjuryData? Injury { get; set; }

		/// <summary>Career totals before the current season (older saves don't have it).</summary>
		public CareerStats? Career { get; set; }
	}

	private class InjuryData
	{
		public int PlayerId { get; set; }
		public string Type { get; set; } = "";
		public DateOnly StartDate { get; set; }
		public DateOnly ReturnDate { get; set; }
	}

	private class GameData
	{
		public DateOnly Date { get; set; }
		public string Home { get; set; } = "";
		public string Away { get; set; } = "";
		public int OvertimePeriods { get; set; }
		public List<int[]>? HomeLines { get; set; }
		public List<int[]>? AwayLines { get; set; }
		public List<InjuryData>? Injuries { get; set; }
	}
}
