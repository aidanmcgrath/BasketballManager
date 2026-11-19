using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A draft prospect and what the scouts think of him. His real overall stays hidden until he's drafted;
/// before that, only the scouted estimate (and how sure the scouts are) is shown.
/// </summary>
public class DraftProspect
{
	public Player Player { get; }

	/// <summary>The scouts' best guess at his overall (not shown exactly; see <see cref="RangeLow"/>-<see cref="RangeHigh"/>).</summary>
	public double EstimatedOverall { get; }

	/// <summary>Where he's projected to go (1 = first pick), from the scouting estimates.</summary>
	public int ProjectedPick { get; set; }

	/// <summary>The scouted overall range shown to the user. Wider for lesser-known prospects.</summary>
	public int RangeLow { get; set; }
	public int RangeHigh { get; set; }

	public DraftProspect(Player player, double estimatedOverall)
	{
		Player = player;
		EstimatedOverall = estimatedOverall;
	}
}

/// <summary>One pick in the draft: who owns it, and who they took.</summary>
public class DraftPick
{
	/// <summary>Overall pick number (1-60).</summary>
	public int Number { get; }
	public int Round { get; }

	/// <summary>Pick number within the round (1-30).</summary>
	public int PickInRound { get; }
	public Team Team { get; }

	public DraftProspect? Selection { get; set; }

	/// <summary>True if the team passed (no prospects left).</summary>
	public bool Skipped { get; set; }

	/// <summary>
	/// Whether the drafted player was signed to the team. AI picks are signed right away; the user's picks
	/// stay undecided (null) until the user chooses after the draft.
	/// </summary>
	public bool? Signed { get; set; }

	public bool IsMade => Selection is not null || Skipped;

	public DraftPick(int number, int round, int pickInRound, Team team)
	{
		Number = number;
		Round = round;
		PickInRound = pickInRound;
		Team = team;
	}
}

/// <summary>The draft: the prospect pool and the order of picks (two rounds, worst record picks first).</summary>
public class Draft
{
	public const int Rounds = 2;

	/// <summary>Calendar year of the draft, e.g. 2027 after the 2026-27 season.</summary>
	public int Year { get; }

	/// <summary>Every prospect, in projected order.</summary>
	public List<DraftProspect> Prospects { get; } = new();
	public List<DraftPick> Picks { get; } = new();

	public Draft(int year)
	{
		Year = year;
	}

	/// <summary>The next pick to be made, or null once the draft is over.</summary>
	public DraftPick? CurrentPick => Picks.FirstOrDefault(p => !p.IsMade);
	public bool IsComplete => CurrentPick is null;

	public IEnumerable<DraftProspect> Available =>
		Prospects.Where(p => Picks.All(pick => pick.Selection != p)).OrderBy(p => p.ProjectedPick);

	public DraftPick? PickOf(DraftProspect prospect) => Picks.FirstOrDefault(p => p.Selection == prospect);

	/// <summary>The team's picks whose players haven't been signed or let go yet.</summary>
	public IEnumerable<DraftPick> UndecidedPicks(Team team) =>
		Picks.Where(p => p.Team == team && p.Selection is not null && p.Signed is null);
}
