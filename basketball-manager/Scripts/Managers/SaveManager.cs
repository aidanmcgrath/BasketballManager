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

		var file = new SaveFile
		{
			Version = SaveVersion,
			Coach = new CoachData { FirstName = coach.FirstName, LastName = coach.LastName, HasSeenPlayoffIntro = coach.HasSeenPlayoffIntro },
			UserTeam = userTeam.Abbreviation,
			SeasonStartYear = season.StartYear,
			CurrentDate = season.CurrentDate,
			Teams = league.Teams.Select(team => new TeamData
			{
				Abbreviation = team.Abbreviation,
				OffensiveStrategy = team.OffensiveStrategy,
				DefensiveStrategy = team.DefensiveStrategy,
				Players = team.Roster.Select(p => ToData(p, playerIds[p])).ToList(),
			}).ToList(),
			Games = season.Games.Select(game => ToData(game, playerIds)).ToList(),
			// Only played postseason games are stored; the bracket is rebuilt from the standings and these results.
			PlayoffGames = season.Playoffs?.AllGames.Where(g => g.IsPlayed).Select(game => ToData(game, playerIds)).ToList(),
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
		Ratings = Enum.GetValues<RatingType>().Select(r => p.Ratings.Get(r)).ToArray(),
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
			foreach (var playerData in teamData.Players)
			{
				var player = FromData(playerData);
				players[playerData.Id] = player;
				team.Roster.Add(player);
			}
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

		var league = new League(teams.Values.ToList(), season);
		var coach = new Coach(file.Coach.FirstName, file.Coach.LastName) { HasSeenPlayoffIntro = file.Coach.HasSeenPlayoffIntro };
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
	}

	private class CoachData
	{
		public string FirstName { get; set; } = "";
		public string LastName { get; set; } = "";
		public bool HasSeenPlayoffIntro { get; set; }
	}

	private class TeamData
	{
		public string Abbreviation { get; set; } = "";
		public OffensiveStrategy OffensiveStrategy { get; set; }
		public DefensiveStrategy DefensiveStrategy { get; set; }
		public List<PlayerData> Players { get; set; } = new();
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
		public int[] Ratings { get; set; } = Array.Empty<int>();
		public InjuryData? Injury { get; set; }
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
