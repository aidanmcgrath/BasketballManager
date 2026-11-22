using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Runs the draft.
///
/// Prospects: about 70 players, aged 19-22, most rated in the 60s with a handful of standouts.
///
/// Scouting: nobody knows a prospect's true overall. Each one gets a scouted estimate (true overall plus
/// some error), and the projected order comes from those estimates. The error is small for the best
/// prospects (heavily scouted, so the top of the board is usually right) and grows further down, so late
/// picks are much more of a gamble. The user sees a range around the estimate, wider for later prospects.
///
/// AI teams draft from the same estimates, with their own small differences of opinion and a slight
/// preference for positions they're short at.
/// </summary>
public static class DraftManager
{
	public const int ProspectCount = 70;

	// True overalls of prospects: a bell curve, re-rolled outside the limits.
	private const double ProspectOverallMean = 67;
	private const double ProspectOverallStdDev = 4.5;
	private const int ProspectMinOverall = 60;
	private const int ProspectMaxOverall = 86;

	private static readonly (int Age, double Weight)[] ProspectAges = { (19, 35), (20, 30), (21, 20), (22, 15) };

	// Scouting error (standard deviation, in OVR points) for the best prospect, plus this much per spot further down.
	private const double ScoutingErrorAtTop = 0.3;
	private const double ScoutingErrorPerRank = 0.08;

	/// <summary>Half-width of the shown OVR range: this much at the top of the board, plus this per projected spot.</summary>
	private const double RangeAtTop = 1.0;
	private const double RangePerPick = 0.06;

	/// <summary>How much AI teams' opinions differ from the consensus (OVR points), and their bonus for a needed position.</summary>
	private const double AiOpinionStdDev = 1.5;
	private const double AiPositionNeedBonus = 1.5;

	// Rookie contracts: first-rounders get 4 years on a scale from #1 down to #30; second-rounders 2 cheap years.
	private const int FirstRoundYears = 4;
	private const int SecondRoundYears = 2;
	private const double TopPickSalary = 10.5;
	private const double LastFirstRoundSalary = 2.2;
	private const decimal SecondRoundSalary = 1.2m;

	/// <summary>Sets up the draft: the prospect pool and two rounds of picks, worst regular-season record first.</summary>
	public static Draft Create(League league, Random random)
	{
		var season = league.Season;
		var draft = new Draft(season.StartYear + 1);

		// True overalls first, so scouting error can depend on how good each prospect really is.
		var players = Enumerable.Range(0, ProspectCount)
			.Select(_ => PlayerFactory.GenerateProspect(
				(Position)random.Next(Enum.GetValues<Position>().Length),
				RollProspectOverall(random),
				PickWeighted(ProspectAges, random),
				random))
			.OrderByDescending(p => p.Overall)
			.ToList();

		for (int trueRank = 0; trueRank < players.Count; trueRank++)
		{
			double error = ScoutingErrorAtTop + ScoutingErrorPerRank * trueRank;
			draft.Prospects.Add(new DraftProspect(players[trueRank], players[trueRank].Overall + random.NextGaussian(0, error)));
		}

		// Projected order and shown ranges come from the estimates.
		var projected = draft.Prospects.OrderByDescending(p => p.EstimatedOverall).ToList();
		draft.Prospects.Clear();
		for (int i = 0; i < projected.Count; i++)
		{
			var prospect = projected[i];
			prospect.ProjectedPick = i + 1;
			int halfWidth = (int)Math.Round(RangeAtTop + RangePerPick * i);
			int center = (int)Math.Round(prospect.EstimatedOverall);
			prospect.RangeLow = center - halfWidth;
			prospect.RangeHigh = center + halfWidth;
			draft.Prospects.Add(prospect);
		}

		// Same order both rounds: worst record first (ties: fewer wins, then worse point differential).
		var order = Enum.GetValues<Conference>()
			.SelectMany(season.Standings)
			.OrderBy(r => r.WinPct)
			.ThenBy(r => r.Wins)
			.ThenBy(r => r.PointDifferentialPerGame)
			.Select(r => r.Team)
			.ToList();
		// Traded picks go to their new owners (the spot still comes from the original team's record).
		for (int round = 1; round <= Draft.Rounds; round++)
		{
			for (int i = 0; i < order.Count; i++)
			{
				var owner = league.PickOwner(new FuturePick(draft.Year, round, order[i]));
				draft.Picks.Add(new DraftPick(draft.Picks.Count + 1, round, i + 1, owner)
				{
					Via = owner == order[i] ? null : order[i],
				});
			}
		}
		league.ClearTradedPicksThrough(draft.Year);
		return draft;
	}

	private static int RollProspectOverall(Random random)
	{
		while (true)
		{
			int overall = (int)Math.Round(random.NextGaussian(ProspectOverallMean, ProspectOverallStdDev));
			if (overall >= ProspectMinOverall && overall <= ProspectMaxOverall)
				return overall;
		}
	}

	private static int PickWeighted((int Value, double Weight)[] options, Random random)
	{
		double roll = random.NextDouble() * options.Sum(o => o.Weight);
		foreach (var (value, weight) in options)
		{
			roll -= weight;
			if (roll < 0)
				return value;
		}
		return options[^1].Value;
	}

	/// <summary>Makes AI picks until it's the user's turn (or the draft is over).</summary>
	public static void SimulateUntilUserPick(League league, Draft draft, Team userTeam, Random random)
	{
		while (draft.CurrentPick is { } pick && pick.Team != userTeam)
			MakeAiPick(league, draft, pick, random);
	}

	/// <summary>
	/// The user drafts <paramref name="prospect"/> with their current pick. He isn't signed yet: after the draft,
	/// the user decides whether to sign him (making room on a full roster) or let him go.
	/// </summary>
	public static void UserPick(Draft draft, Team userTeam, DraftProspect prospect)
	{
		if (draft.CurrentPick is not { } pick || pick.Team != userTeam)
			throw new InvalidOperationException("It isn't the user's pick.");
		Select(pick, prospect, signNow: false);
	}

	/// <summary>
	/// Finishes the draft (making any picks still left, including the user's, by the consensus board),
	/// treats any of the user's picks still undecided as not signed, and sends every undrafted prospect
	/// (and unsigned pick) to free agency.
	/// </summary>
	public static void Finish(League league, Draft draft, Team userTeam, Random random)
	{
		while (draft.CurrentPick is { } pick)
		{
			if (pick.Team == userTeam)
			{
				if (draft.Available.FirstOrDefault() is { } best)
					Select(pick, best, signNow: false);
				else
					pick.Skipped = true;
			}
			else
			{
				MakeAiPick(league, draft, pick, random);
			}
		}

		// The user's picks they never decided on aren't signed.
		foreach (var pick in draft.UndecidedPicks(userTeam).ToList())
			DeclinePick(league, pick);

		foreach (var prospect in draft.Available.ToList())
		{
			if (!league.FreeAgents.Contains(prospect.Player))
				league.FreeAgents.Add(prospect.Player);
		}

		foreach (var team in league.Teams.Where(t => t != userTeam))
			Lineup.AssignDefaultMinutes(team);
	}

	/// <summary>
	/// An AI team takes the prospect it rates highest: the scouted estimate, its own slight difference of
	/// opinion, and a small bonus for a position it's short at. With a full roster, it first lets its
	/// lowest-rated player go to free agency.
	/// </summary>
	private static void MakeAiPick(League league, Draft draft, DraftPick pick, Random random)
	{
		var team = pick.Team;
		var choice = draft.Available
			.Select(p => (Prospect: p, Score: p.EstimatedOverall + random.NextGaussian(0, AiOpinionStdDev)
				+ (team.Roster.Count(r => r.Position == p.Player.Position) < 2 ? AiPositionNeedBonus : 0)))
			.OrderByDescending(x => x.Score)
			.Select(x => x.Prospect)
			.FirstOrDefault();
		if (choice is null)
		{
			pick.Skipped = true;
			return;
		}

		if (team.Roster.Count >= FreeAgencyManager.MaxRosterSize)
		{
			var cut = team.Roster.OrderBy(p => p.Overall).First();
			team.Roster.Remove(cut);
			cut.AssignedMinutes = 0;
			league.FreeAgents.Add(cut);
		}
		Select(pick, choice, signNow: true);
	}

	/// <summary>
	/// Signs the user's draft pick to his rookie contract. With a full roster, <paramref name="release"/>
	/// (a current player) is let go to free agency to make room; the rotation is then re-done if he had minutes.
	/// </summary>
	public static void SignPick(League league, Team userTeam, DraftPick pick, Player? release)
	{
		if (pick.Selection is not { } selection || pick.Signed is not null)
			throw new InvalidOperationException("This pick has already been decided.");

		if (userTeam.Roster.Count >= FreeAgencyManager.MaxRosterSize)
		{
			if (release is null || !userTeam.Roster.Contains(release))
				throw new InvalidOperationException("The roster is full: choose a player to release.");
			bool hadMinutes = release.AssignedMinutes > 0;
			userTeam.Roster.Remove(release);
			release.AssignedMinutes = 0;
			release.ContractYearsRemaining = 0;
			league.FreeAgents.Add(release);
			if (hadMinutes)
				Lineup.AssignDefaultMinutes(userTeam);
		}

		pick.Signed = true;
		selection.Player.AssignedMinutes = 0;
		userTeam.Roster.Add(selection.Player);
	}

	/// <summary>The user doesn't sign his draft pick: the player becomes a free agent.</summary>
	public static void DeclinePick(League league, DraftPick pick)
	{
		if (pick.Selection is not { } selection || pick.Signed is not null)
			return;
		pick.Signed = false;
		selection.Player.ContractYearsRemaining = 0;
		selection.Player.Salary = ContractNegotiation.MinSalary;
		if (!league.FreeAgents.Contains(selection.Player))
			league.FreeAgents.Add(selection.Player);
	}

	/// <summary>
	/// Records the pick and gives the player a rookie contract. AI teams sign him right away; the user's
	/// picks wait until the user decides whether to sign them (after the draft).
	/// </summary>
	private static void Select(DraftPick pick, DraftProspect prospect, bool signNow)
	{
		pick.Selection = prospect;
		var player = prospect.Player;

		if (pick.Round == 1)
		{
			double t = (30 - pick.PickInRound) / 29.0;
			player.ContractYearsRemaining = FirstRoundYears;
			player.Salary = (decimal)(LastFirstRoundSalary + (TopPickSalary - LastFirstRoundSalary) * t * t);
		}
		else
		{
			player.ContractYearsRemaining = SecondRoundYears;
			player.Salary = SecondRoundSalary;
		}
		player.AssignedMinutes = 0;
		if (signNow)
		{
			pick.Signed = true;
			pick.Team.Roster.Add(player);
		}
	}
}
