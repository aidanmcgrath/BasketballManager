using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// What players ask for in a new contract, and the league-wide side of the Contract Extensions step.
///
/// Asking salary is mostly about overall (the same curve as generated salaries), with a smaller effect
/// from age (players past 30 ask for less). Asking length is mostly about age (young players want long
/// deals, veterans get short ones), with a smaller effect from overall. A little randomness means two
/// identical players ask for similar but not identical deals.
/// </summary>
public static class ContractManager
{
	// Years: young players want ~5 years, dropping about a third of a year per year of age past 26.
	private const double YearsAtYoungAge = 4.6;
	private const int YearsDeclineStartAge = 26;
	private const double YearsLostPerYearOfAge = 0.32;
	private const double YearsPerOverallPoint = 0.035;
	private const double YearsNoise = 0.35;

	// Salary: the overall-based curve, scaled by age, plus a few percent of noise.
	private const double SalaryNoise = 0.04;

	/// <summary>Hidden flexibility: the share of their ask players will settle for (somewhere in this range).</summary>
	private const double MinFlexibility = 0.86;
	private const double MaxFlexibility = 0.95;

	public static int AskingYears(Player player, Random random)
	{
		double years = YearsAtYoungAge
			- YearsLostPerYearOfAge * Math.Max(0, player.Age - YearsDeclineStartAge)
			+ YearsPerOverallPoint * (player.Overall - 75)
			+ random.NextGaussian(0, YearsNoise);
		return Math.Clamp((int)Math.Round(years), ContractNegotiation.MinYears, ContractNegotiation.MaxYears);
	}

	/// <summary>Age effect on salary: young players ask for a bit less, players past 29 for less each year.</summary>
	private static double AgeSalaryFactor(int age) =>
		age <= 23 ? 0.92 :
		age <= 29 ? 1.0 :
		Math.Max(0.7, 1.0 - 0.04 * (age - 29));

	public static decimal AskingSalary(Player player, Random random)
	{
		double salary = PlayerFactory.BaseSalaryForOverall(player.Overall)
			* AgeSalaryFactor(player.Age)
			* (1 + random.NextGaussian(0, SalaryNoise));
		salary = Math.Clamp(salary, (double)ContractNegotiation.MinSalary, (double)ContractNegotiation.MaxSalary);
		// Never below his league minimum or above the max contract for his experience.
		return SalaryCap.ClampSalary(player, Math.Round((decimal)salary, 1, MidpointRounding.AwayFromZero));
	}

	/// <summary>
	/// What a free agent asks for during the season: the salary for his overall and age, with no randomness
	/// (so it's the same each time you look), less the Negotiator perk's discount.
	/// </summary>
	public static decimal InSeasonAskingSalary(Player player, int negotiatorLevel = 0)
	{
		double salary = PlayerFactory.BaseSalaryForOverall(player.Overall)
			* AgeSalaryFactor(player.Age)
			* (1 - CoachPerks.NegotiatorMinimumDiscount(negotiatorLevel));
		salary = Math.Clamp(salary, (double)ContractNegotiation.MinSalary, (double)ContractNegotiation.MaxSalary);
		return SalaryCap.ClampSalary(player, Math.Round((decimal)salary, 1, MidpointRounding.AwayFromZero));
	}

	/// <summary>Free agents ask for this much more than they would from their own team.</summary>
	public const double FreeAgentMarkup = 1.12;

	/// <summary>A new negotiation with an asking contract and a hidden minimum.</summary>
	/// <param name="freeAgent">True for a free agent (asks for more than in an extension).</param>
	public static ContractNegotiation OpenNegotiation(Player player, Random random, bool freeAgent = false)
	{
		decimal ask = AskingSalary(player, random);
		if (freeAgent)
			ask = SalaryCap.ClampSalary(player, Math.Round(ask * (decimal)FreeAgentMarkup, 1, MidpointRounding.AwayFromZero));
		double flexibility = MinFlexibility + random.NextDouble() * (MaxFlexibility - MinFlexibility);
		decimal minimum = Math.Max(SalaryCap.MinimumSalary(player), Math.Round(ask * (decimal)flexibility, 2));
		return new ContractNegotiation(player, AskingYears(player, random), ask, minimum) { IsFreeAgent = freeAgent };
	}

	/// <summary>
	/// Start of the Contract Extensions step: the season that just ended comes off every contract,
	/// and talks open with each of the user's players whose contract is now up.
	/// </summary>
	public static void BeginExtensions(League league, Team userTeam, Offseason offseason, Random random)
	{
		foreach (var player in league.Teams.SelectMany(t => t.Roster))
			player.ContractYearsRemaining = Math.Max(0, player.ContractYearsRemaining - 1);
		SalaryCap.AdvanceDeadMoney(league.Teams);

		foreach (var player in userTeam.Roster.Where(p => p.ContractYearsRemaining == 0).OrderByDescending(p => p.Overall))
			offseason.Negotiations.Add(OpenNegotiation(player, random));

		offseason.ExtensionsStarted = true;
	}

	/// <summary>
	/// End of the step. The user's players without a deal become free agents. AI teams re-sign their
	/// expiring players at their asking price, more often the better the player; the rest become free agents.
	/// </summary>
	public static void FinishExtensions(League league, Team userTeam, Offseason offseason, Random random)
	{
		var leaving = new List<(Team Team, Player Player)>();

		foreach (var negotiation in offseason.Negotiations.Where(n => n.Status != NegotiationStatus.Signed))
		{
			negotiation.Release(); // anyone still in talks is let go
			leaving.Add((userTeam, negotiation.Player));
		}

		foreach (var team in league.Teams.Where(t => t != userTeam))
		{
			foreach (var player in team.Roster.Where(p => p.ContractYearsRemaining == 0).ToList())
			{
				if (random.NextDouble() < AiResignChance(player))
				{
					player.ContractYearsRemaining = AskingYears(player, random);
					player.Salary = AskingSalary(player, random);
				}
				else
				{
					leaving.Add((team, player));
				}
			}
		}

		foreach (var (team, player) in leaving)
		{
			team.Roster.Remove(player);
			player.AssignedMinutes = 0;
			league.FreeAgents.Add(player);
		}

		foreach (var team in leaving.Select(l => l.Team).Distinct())
			Lineup.AssignDefaultMinutes(team);
	}

	/// <summary>AI teams keep good players far more often than fringe ones.</summary>
	private static double AiResignChance(Player player) =>
		Math.Clamp(0.35 + (player.Overall - 70) * 0.04, 0.25, 0.9);
}
