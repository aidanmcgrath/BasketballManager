using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The user: the team's head coach.</summary>
public class Coach
{
	public const int MaxNameLength = 20;

	public string FirstName { get; }
	public string LastName { get; }

	public Coach(string firstName, string lastName)
	{
		FirstName = firstName;
		LastName = lastName;
	}

	/// <summary>True once the assistant coach has explained the playoffs (shown the first time the team qualifies).</summary>
	public bool HasSeenPlayoffIntro { get; set; }

	/// <summary>True once Coach Johnson's new-season talk has been shown (only before the first new season).</summary>
	public bool HasSeenNewSeasonTalk { get; set; }

	/// <summary>True once Coach Johnson has explained the Trades screen (shown the first visit).</summary>
	public bool HasSeenTradesTip { get; set; }

	/// <summary>True once Coach Johnson has explained the in-season free agent list (shown the first visit).</summary>
	public bool HasSeenFreeAgencyTip { get; set; }

	/// <summary>Where the user is in Coach Johnson's first-game tour (<see cref="TutorialStep.Done"/> once finished or skipped).</summary>
	public TutorialStep TutorialStep { get; set; } = TutorialStep.OpenRoster;

	/// <summary>e.g. "Alex Smith" (for records, save files, etc.).</summary>
	public string FullName => $"{FirstName} {LastName}";

	/// <summary>How people address the user directly, e.g. "Coach Smith".</summary>
	public string AddressedAs => $"Coach {LastName}";

	/// <summary>A head coach for a team the user doesn't control (a random name, no perks).</summary>
	public static Coach Generate(Random random)
	{
		var (first, last) = PlayerFactory.RandomName(random);
		return new Coach(first, last) { TutorialStep = TutorialStep.Done };
	}

	// ---------------------------------------------------------------------
	// Awards
	// ---------------------------------------------------------------------

	/// <summary>How many times this coach has won each award (only awards won are listed).</summary>
	public Dictionary<AwardType, int> Awards { get; private set; } = new();

	public int AwardCount(AwardType type) => Awards.GetValueOrDefault(type);

	/// <summary>Records one more win of <paramref name="type"/>. Returns the coach's total for that award.</summary>
	public int AddAward(AwardType type) => Awards[type] = AwardCount(type) + 1;

	// ---------------------------------------------------------------------
	// Experience and perks
	// ---------------------------------------------------------------------

	/// <summary>All the XP earned over the coach's career.</summary>
	public int Experience { get; private set; }

	/// <summary>Current level (starts at 1). Every level after the first is worth one perk point.</summary>
	public int Level => CoachXp.LevelFor(Experience);

	/// <summary>XP earned toward the next level, and how much that level takes in total.</summary>
	public (int Progress, int Needed) LevelProgress =>
		(Experience - CoachXp.TotalXpForLevel(Level), CoachXp.XpToNextLevel(Level));

	private readonly Dictionary<CoachPerk, int> _perkLevels = new();

	/// <summary>Current level (0-3) of every perk.</summary>
	public IReadOnlyDictionary<CoachPerk, int> PerkLevels => _perkLevels;

	public int PerkLevel(CoachPerk perk) => _perkLevels.GetValueOrDefault(perk);

	/// <summary>Perk points earned (one per level gained; none at level 1) but not yet spent.</summary>
	public int UnspentPoints => Math.Max(0, Level - 1 - _perkLevels.Values.Sum());

	public bool CanUpgrade(CoachPerk perk) => UnspentPoints > 0 && PerkLevel(perk) < CoachPerks.MaxLevel;

	/// <summary>Spends a point on <paramref name="perk"/>. Returns false if there's no point to spend or it's maxed.</summary>
	public bool Upgrade(CoachPerk perk)
	{
		if (!CanUpgrade(perk))
			return false;
		_perkLevels[perk] = PerkLevel(perk) + 1;
		return true;
	}

	/// <summary>Adds XP. Returns how many levels were gained (usually 0).</summary>
	public int AddExperience(int amount)
	{
		int before = Level;
		Experience += Math.Max(0, amount);
		return Level - before;
	}

	/// <summary>Restores XP, perks and awards from a save.</summary>
	public void Restore(int experience, IReadOnlyDictionary<CoachPerk, int>? perks, IReadOnlyDictionary<AwardType, int>? awards = null)
	{
		Awards = awards is null ? new() : new Dictionary<AwardType, int>(awards);
		Experience = Math.Max(0, experience);
		_perkLevels.Clear();
		foreach (var (perk, level) in perks ?? new Dictionary<CoachPerk, int>())
			_perkLevels[perk] = Math.Clamp(level, 0, CoachPerks.MaxLevel);
	}
}
