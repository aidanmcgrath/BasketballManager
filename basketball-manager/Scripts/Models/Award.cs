using System.Collections.Generic;

/// <summary>End-of-season awards, in the order they're presented (MVP first, Coach of the Year last).</summary>
public enum AwardType
{
	MostValuablePlayer,
	DefensivePlayerOfTheYear,
	RookieOfTheYear,
	SixthManOfTheYear,
	AllNbaSecondTeam,
	AllNbaFirstTeam,
	CoachOfTheYear,
}

public static class AwardTypeExtensions
{
	public static string DisplayName(this AwardType type) => type switch
	{
		AwardType.MostValuablePlayer => "Most Valuable Player",
		AwardType.DefensivePlayerOfTheYear => "Defensive Player of the Year",
		AwardType.RookieOfTheYear => "Rookie of the Year",
		AwardType.SixthManOfTheYear => "Sixth Man of the Year",
		AwardType.AllNbaFirstTeam => "All-NBA First Team",
		AwardType.AllNbaSecondTeam => "All-NBA Second Team",
		_ => "Coach of the Year",
	};

	/// <summary>e.g. "MVP", "DPOY".</summary>
	public static string ShortName(this AwardType type) => type switch
	{
		AwardType.MostValuablePlayer => "MVP",
		AwardType.DefensivePlayerOfTheYear => "DPOY",
		AwardType.RookieOfTheYear => "ROY",
		AwardType.SixthManOfTheYear => "6MOY",
		AwardType.AllNbaFirstTeam => "All-NBA 1st",
		AwardType.AllNbaSecondTeam => "All-NBA 2nd",
		_ => "COY",
	};

	public static bool IsCoachAward(this AwardType type) => type == AwardType.CoachOfTheYear;

	/// <summary>Awards given to a group of five players at once (shown together on one screen).</summary>
	public static bool IsTeamAward(this AwardType type) => type is AwardType.AllNbaFirstTeam or AwardType.AllNbaSecondTeam;
}

/// <summary>One contender in an awards race: name, team and a one-line summary of their case.</summary>
public class AwardRaceEntry
{
	public string Name { get; set; } = "";
	public string TeamAbbreviation { get; set; } = "";

	/// <summary>e.g. "31.2 PTS · 5.1 REB · 9.8 AST · 42-15".</summary>
	public string Detail { get; set; } = "";

	public bool IsUsers { get; set; }
}

/// <summary>The current leaders for one award, best first.</summary>
public class AwardRace
{
	public AwardType Type { get; set; }
	public List<AwardRaceEntry> Leaders { get; set; } = new();
}

/// <summary>One player on an All-NBA team.</summary>
public class AwardTeamMember
{
	public string Name { get; set; } = "";

	/// <summary>e.g. "G", "F", "C" (the slot he was picked for).</summary>
	public string Slot { get; set; } = "";

	/// <summary>e.g. "PG".</summary>
	public string Position { get; set; } = "";

	public string TeamAbbreviation { get; set; } = "";
	public bool IsUsers { get; set; }

	/// <summary>How many times he's made this team, including this one.</summary>
	public int CareerCount { get; set; }

	public List<AwardStat> Stats { get; set; } = new();
}

/// <summary>One stat shown on an award screen, e.g. ("PPG", "31.2").</summary>
public class AwardStat
{
	public string Label { get; set; } = "";
	public string Value { get; set; } = "";

	public AwardStat() { }

	public AwardStat(string label, string value)
	{
		Label = label;
		Value = value;
	}
}

/// <summary>
/// The winner of one award, with a snapshot of what's shown on its screen (stat line, a note, the other
/// finalists). Plain data, so it's saved as-is and looks the same after a reload, even once rosters and
/// ratings have changed over the offseason.
/// </summary>
public class AwardResult
{
	public AwardType Type { get; set; }

	/// <summary>The winning player's or coach's full name.</summary>
	public string WinnerName { get; set; } = "";

	/// <summary>e.g. "Point Guard" for players, "Head Coach" for coaches.</summary>
	public string Role { get; set; } = "";

	public string TeamAbbreviation { get; set; } = "";

	/// <summary>True if the winner is the user, or one of the user's players.</summary>
	public bool IsUsers { get; set; }

	/// <summary>A line about the season, e.g. "Led the Celtics to a 58-24 record (1st in the East)".</summary>
	public string Note { get; set; } = "";

	/// <summary>How many times the winner has won this award, including this one.</summary>
	public int CareerCount { get; set; }

	public List<AwardStat> Stats { get; set; } = new();

	/// <summary>The runners-up, best first, e.g. "Jayson Tatum (BOS)".</summary>
	public List<string> Finalists { get; set; } = new();

	/// <summary>Coach XP the user earned from this award (0 if none).</summary>
	public int XpEarned { get; set; }

	/// <summary>The five players, for All-NBA teams (empty for single-winner awards).</summary>
	public List<AwardTeamMember> Members { get; set; } = new();
}
