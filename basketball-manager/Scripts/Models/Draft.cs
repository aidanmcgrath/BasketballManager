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

	/// <summary>
	/// The league's scouted overall range (what a coach without Scout Master sees). Wider for lesser-known
	/// prospects. Use <see cref="ScoutedRange"/> for what the user actually sees.
	/// </summary>
	public int RangeLow { get; set; }
	public int RangeHigh { get; set; }

	public DraftProspect(Player player, double estimatedOverall)
	{
		Player = player;
		EstimatedOverall = estimatedOverall;
	}

	/// <summary>
	/// The overall range the user sees with their Scout Master perk at <paramref name="scoutLevel"/>: the scouts'
	/// miss is cut down (the estimate moves toward his real overall) and the range narrows. Level 0 is the
	/// league's range. Worked out from saved values, so it updates as soon as the perk is upgraded.
	/// </summary>
	public (int Low, int High) ScoutedRange(int scoutLevel)
	{
		var (errorFactor, rangeFactor) = CoachPerks.Scouting(scoutLevel);
		double estimate = Player.Overall + (EstimatedOverall - Player.Overall) * errorFactor;
		int center = (int)System.Math.Round(estimate);
		int halfWidth = (int)System.Math.Round((RangeHigh - RangeLow) / 2.0 * rangeFactor);
		return (center - halfWidth, center + halfWidth);
	}

	/// <summary>e.g. "64–70", or just "67" when scouting is certain.</summary>
	public string ScoutedRangeText(int scoutLevel)
	{
		var (low, high) = ScoutedRange(scoutLevel);
		return low == high ? low.ToString() : $"{low}–{high}";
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

	/// <summary>The team making the pick (its owner).</summary>
	public Team Team { get; }

	/// <summary>The team whose record decided this spot, if the pick was traded to <see cref="Team"/>; otherwise null.</summary>
	public Team? Via { get; init; }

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
