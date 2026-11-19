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

		var reaction = talks.MakeOffer(years, salary);
		if (talks.Status == NegotiationStatus.Signed)
		{
			Move(league, talks.Player, userTeam);
			return reaction;
		}

		if (talks.IsOpen && talks.OffersMade <= OffersThatCanLoseThePlayer && random.NextDouble() < SignedElsewhereChance
			&& PickTeamFor(league, userTeam, talks.Player, random) is { } team)
		{
			talks.SignElsewhere(team, talks.AskingYears, talks.AskingSalary);
			Move(league, talks.Player, team);
		}
		return reaction;
	}

	/// <summary>
	/// End of the step: each AI team signs the best remaining free agents (favoring positions it's short at)
	/// until it has <see cref="AiRosterTarget"/> players. Anyone left stays unsigned.
	/// </summary>
	public static void Finish(League league, Team userTeam, Offseason offseason, Random random)
	{
		var asks = offseason.FreeAgentTalks.ToDictionary(t => t.Player);

		bool signedSomeone = true;
		while (signedSomeone)
		{
			signedSomeone = false;
			// Teams with the fewest players pick first, one signing at a time, so the best players spread around.
			foreach (var team in league.Teams.Where(t => t != userTeam && t.Roster.Count < AiRosterTarget)
				.OrderBy(t => t.Roster.Count).ThenBy(_ => random.Next()).ToList())
			{
				var pick = league.FreeAgents
					.OrderByDescending(p => p.Overall + (NeedsPosition(team, p.Position) ? 4 : 0))
					.FirstOrDefault();
				if (pick is null)
					break;

				var talks = asks.GetValueOrDefault(pick) ?? ContractManager.OpenNegotiation(pick, random, freeAgent: true);
				if (talks.IsOpen)
					talks.SignElsewhere(team, talks.AskingYears, talks.AskingSalary);
				else
				{
					pick.ContractYearsRemaining = talks.AskingYears;
					pick.Salary = talks.AskingSalary;
				}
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

	/// <summary>An AI team with room for him, preferring one that's short at his position.</summary>
	private static Team? PickTeamFor(League league, Team userTeam, Player player, Random random) =>
		league.Teams
			.Where(t => t != userTeam && t.Roster.Count < MaxRosterSize)
			.OrderByDescending(t => NeedsPosition(t, player.Position))
			.ThenBy(_ => random.Next())
			.FirstOrDefault();
}
