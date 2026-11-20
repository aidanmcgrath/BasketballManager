using System.Collections.Generic;

/// <summary>The steps of the offseason, in order.</summary>
public enum OffseasonStage
{
	/// <summary>The season's awards, presented one at a time.</summary>
	Awards,
	Retirements,
	ContractExtensions,
	FreeAgency,
	Draft,
	Progression,
	NewSeason,
}

public static class OffseasonStageExtensions
{
	public static string DisplayName(this OffseasonStage stage) => stage switch
	{
		OffseasonStage.Awards => "Season Awards",
		OffseasonStage.Retirements => "Player Retirements",
		OffseasonStage.ContractExtensions => "Contract Extensions",
		OffseasonStage.FreeAgency => "Free Agency",
		OffseasonStage.Draft => "Draft",
		OffseasonStage.Progression => "Player Progression",
		_ => "New Season",
	};
}

/// <summary>A player who retired this offseason, with a snapshot of who they were when they left.</summary>
public class Retirement
{
	public Player Player { get; }

	/// <summary>The team they last played for.</summary>
	public Team Team { get; }

	public int Age { get; }
	public int Overall { get; }
	public CareerStats Career { get; }

	/// <summary>The injury that pushed them into retirement, if one did (e.g. "Torn ACL"); otherwise null.</summary>
	public string? InjuryReason { get; }

	public Retirement(Player player, Team team, int age, int overall, CareerStats career, string? injuryReason)
	{
		Player = player;
		Team = team;
		Age = age;
		Overall = overall;
		Career = career;
		InjuryReason = injuryReason;
	}
}

/// <summary>The offseason after a season's playoffs: which step it's on, and what has happened so far.</summary>
public class Offseason
{
	/// <summary>The step the user is on (not yet finished).</summary>
	public OffseasonStage Stage { get; set; } = OffseasonStage.Awards;

	/// <summary>The season's award winners, in presentation order (empty for saves from before awards existed).</summary>
	public List<AwardResult> Awards { get; } = new();

	public List<Retirement> Retirements { get; } = new();

	/// <summary>True once the Contract Extensions step has been set up (contracts ticked down, talks opened).</summary>
	public bool ExtensionsStarted { get; set; }

	/// <summary>Talks with the user's players whose contracts expired.</summary>
	public List<ContractNegotiation> Negotiations { get; } = new();

	/// <summary>True once the Free Agency step has been set up (asking contracts decided for every free agent).</summary>
	public bool FreeAgencyStarted { get; set; }

	/// <summary>One negotiation per free agent available at the start of free agency (best first).</summary>
	public List<ContractNegotiation> FreeAgentTalks { get; } = new();

	/// <summary>The draft, or null until the Draft step is reached.</summary>
	public Draft? Draft { get; set; }

	/// <summary>True once players have aged and developed this offseason.</summary>
	public bool ProgressionApplied { get; set; }

	/// <summary>The user's players before progression (to show how each one changed).</summary>
	public List<PlayerProgression> Progressions { get; } = new();
}

/// <summary>A player's age, overall and ratings before this offseason's progression.</summary>
public class PlayerProgression
{
	public Player Player { get; }
	public int OldAge { get; }
	public int OldOverall { get; }

	/// <summary>Ratings in <see cref="RatingType"/> order.</summary>
	public int[] OldRatings { get; }

	public PlayerProgression(Player player, int oldAge, int oldOverall, int[] oldRatings)
	{
		Player = player;
		OldAge = oldAge;
		OldOverall = oldOverall;
		OldRatings = oldRatings;
	}

	public int OldRating(RatingType type) => (int)type < OldRatings.Length ? OldRatings[(int)type] : Player.Ratings.Get(type);
}
