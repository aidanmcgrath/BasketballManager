using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The Free Agency step of the offseason.
///
/// Every free agent has an asking contract (higher than an extension would be). The user negotiates the
/// same way as for extensions, with three offers, except that after each of the first two offers that
/// don't land, there's a chance another team signs the player first. When the step ends, AI teams fill
/// out their rosters with the best players left.
/// </summary>
public static class FreeAgencyManager
{
	public const int MaxRosterSize = 15;

	/// <summary>Chance another team signs the player after each of the user's first two unsuccessful offers.</summary>
	public const double SignedElsewhereChance = 0.20;

	/// <summary>Offers after which the player might sign elsewhere (the first two).</summary>
	private const int OffersThatCanLoseThePlayer = 2;

	/// <summary>AI teams fill up to this many players, leaving room for draft picks.</summary>
	public const int AiRosterTarget = 13;

	/// <summary>Opens talks with every free agent (best first). Talks only actually start when the user makes an offer.</summary>
	public static void Begin(League league, Offseason offseason, Random random)
	{
		// A new salary cap year: every team gets its Mid-Level Exception back.
		foreach (var team in league.Teams)
			team.MidLevelUsed = 0;
		foreach (var player in league.FreeAgents.OrderByDescending(p => p.Overall))
			offseason.FreeAgentTalks.Add(ContractManager.OpenNegotiation(player, random, freeAgent: true));
		offseason.FreeAgencyStarted = true;
	}

	/// <summary>
	/// Makes the user's offer. If he accepts, he joins the user's team. If not (and talks are still open after
	/// one of the first two offers), another team may sign him instead.
	/// </summary>
	public static OfferReaction MakeOffer(League league, Team userTeam, ContractNegotiation talks, int years, decimal salary, Random random)
	{
		if (userTeam.Roster.Count >= MaxRosterSize)
			throw new InvalidOperationException("The roster is full.");
		if (SalaryCap.HowToSign(userTeam, talks.Player, salary) is not { } method)
			throw new InvalidOperationException("The offer doesn't fit under the salary cap.");

		var reaction = talks.MakeOffer(years, salary);
		if (talks.Status == NegotiationStatus.Signed)
		{
			SalaryCap.RecordSigning(userTeam, method, talks.SignedSalary ?? salary);
			Move(league, talks.Player, userTeam);
			return reaction;
		}

		if (talks.IsOpen && talks.OffersMade <= OffersThatCanLoseThePlayer && random.NextDouble() < SignedElsewhereChance
			&& PickTeamFor(league, userTeam, talks.Player, talks.AskingSalary, random) is { } team)
		{
			SalaryCap.RecordSigning(team, SalaryCap.HowToSign(team, talks.Player, talks.AskingSalary)!.Value, talks.AskingSalary);
			talks.SignElsewhere(team, talks.AskingYears, talks.AskingSalary);
			Move(league, talks.Player, team);
		}
		return reaction;
	}

	/// <summary>
	/// Fringe free agents (asking no more than this many times their minimum) settle for a one-year minimum
	/// deal when the only teams with roster spots are over the cap. Better players hold out.
	/// </summary>
	private const decimal TakesMinimumUpTo = 3;

	/// <summary>
	/// End of the step: each AI team signs the best remaining free agents it can fit under the salary cap
	/// (favoring positions it's short at) until it has <see cref="AiRosterTarget"/> players: at their asking
	/// price with cap space or the Mid-Level Exception, or else fringe players on minimum deals. Anyone left
	/// stays unsigned.
	/// </summary>
	public static void Finish(League league, Team userTeam, Offseason offseason, Random random)
	{
		var asks = offseason.FreeAgentTalks.ToDictionary(t => t.Player);
		ContractNegotiation TalksWith(Player player)
		{
			if (!asks.TryGetValue(player, out var talks))
				asks[player] = talks = ContractManager.OpenNegotiation(player, random, freeAgent: true);
			return talks;
		}

		bool signedSomeone = true;
		while (signedSomeone)
		{
			signedSomeone = false;
			// Teams with the fewest players pick first, one signing at a time, so the best players spread around.
			foreach (var team in league.Teams.Where(t => t != userTeam && t.Roster.Count < AiRosterTarget)
				.OrderBy(t => t.Roster.Count).ThenBy(_ => random.Next()).ToList())
			{
				var choice = league.FreeAgents
					.OrderByDescending(p => p.Overall + (NeedsPosition(team, p.Position) ? 4 : 0))
					.Select(p => (Player: p, Talks: TalksWith(p)))
					.Select(x => (x.Player, x.Talks, Method: SalaryCap.HowToSign(team, x.Player, x.Talks.AskingSalary)))
					.FirstOrDefault(x => x.Method is not null
						|| x.Talks.AskingSalary <= SalaryCap.MinimumSalary(x.Player) * TakesMinimumUpTo);
				if (choice.Player is not { } pick)
				{
					// Nobody it can afford: a fringe player turns up who'll take the minimum (picked up next pass).
					league.FreeAgents.Add(RosterMoves.GenerateFreeAgent(random));
					signedSomeone = true;
					continue;
				}

				var talks = choice.Talks;
				var (years, salary, method) = choice.Method is { } fits
					? (talks.AskingYears, talks.AskingSalary, fits)
					: (1, SalaryCap.MinimumSalary(pick), SigningMethod.Minimum);
				SalaryCap.RecordSigning(team, method, salary);
				if (talks.IsOpen)
					talks.SignElsewhere(team, years, salary);
				pick.ContractYearsRemaining = years;
				pick.Salary = salary;
				Move(league, pick, team);
				signedSomeone = true;
			}
		}

		foreach (var team in league.Teams.Where(t => t != userTeam))
			Lineup.AssignDefaultMinutes(team);
	}

	/// <summary>Moves a free agent onto a team (with no minutes yet).</summary>
	private static void Move(League league, Player player, Team team)
	{
		league.FreeAgents.Remove(player);
		player.AssignedMinutes = 0;
		if (!team.Roster.Contains(player))
			team.Roster.Add(player);
	}

	/// <summary>True if the team has fewer than two players at this position.</summary>
	private static bool NeedsPosition(Team team, Position position) =>
		team.Roster.Count(p => p.Position == position) < 2;

	/// <summary>An AI team with a roster spot and room under the cap rules for his ask, preferring one that's short at his position.</summary>
	private static Team? PickTeamFor(League league, Team userTeam, Player player, decimal salary, Random random) =>
		league.Teams
			.Where(t => t != userTeam && t.Roster.Count < MaxRosterSize && SalaryCap.HowToSign(t, player, salary) is not null)
			.OrderByDescending(t => NeedsPosition(t, player.Position))
			.ThenBy(_ => random.Next())
			.FirstOrDefault();
}
