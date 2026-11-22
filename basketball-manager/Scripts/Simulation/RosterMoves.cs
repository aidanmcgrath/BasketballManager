using System;
using System.Linq;

/// <summary>
/// Roster moves the user can make at any time: releasing a player, and (during the season) signing a free
/// agent. Also keeps the in-season free-agent pool stocked.
///
/// The in-season pool is the players nobody signed in the offseason, topped up with made-up fringe players:
/// young players who weren't quite good enough to make a roster, and veterans who are still decent but well
/// past their prime. In-season free agents don't negotiate: they sign for their asking contract.
/// </summary>
public static class RosterMoves
{
	/// <summary>Teams can't release a player if it would leave them with fewer than this many.</summary>
	public const int MinRosterSize = 13;

	/// <summary>The in-season pool is topped up to at least this many players.</summary>
	public const int PoolTarget = 45;

	// Made-up free agents: a mix of young players and veterans.
	private const double YoungShare = 0.55;
	private const int YoungMinAge = 20, YoungMaxAge = 24;
	private const int YoungMinOverall = 62, YoungMaxOverall = 71;
	private const int VeteranMinAge = 31, VeteranMaxAge = 36;
	private const int VeteranMinOverall = 66, VeteranMaxOverall = 74;

	/// <summary>Free agents this age or younger want a two-year deal; older ones sign through the end of the season.</summary>
	private const int TwoYearDealMaxAge = 25;

	/// <summary>True while free agents can be signed outside the offseason's Free Agency step (regular season and playoffs).</summary>
	public static bool InSeasonSigningOpen(League league) => league.Season.Offseason is null;

	public static bool CanRelease(Team team) => team.Roster.Count > MinRosterSize;

	/// <summary>
	/// Releases <paramref name="player"/>: his contract is torn up and he joins the free-agent pool. If he had
	/// minutes, the rotation is redone with Auto-assign so it still adds up for the next game. In the offseason,
	/// any extension talks with him end, and during the Free Agency step he joins the list of free agents.
	/// </summary>
	public static void Release(League league, Team team, Player player, int negotiatorLevel = 0)
	{
		if (!team.Roster.Remove(player))
			return;

		bool hadMinutes = player.AssignedMinutes > 0;
		// The rest of his contract is still owed, and stays on the cap (dead money) until it runs out.
		if (player.ContractYearsRemaining > 0)
			team.DeadMoney.Add(new DeadContract(player.FullName, player.Salary, player.ContractYearsRemaining));
		player.AssignedMinutes = 0;
		player.ContractYearsRemaining = 0;
		if (!league.FreeAgents.Contains(player))
			league.FreeAgents.Add(player);

		if (league.Season.Offseason is { } offseason)
		{
			offseason.Negotiations.RemoveAll(n => n.Player == player);
			if (offseason.Stage == OffseasonStage.FreeAgency && offseason.FreeAgencyStarted
				&& offseason.FreeAgentTalks.All(t => t.Player != player))
			{
				var talks = ContractManager.OpenNegotiation(player, Random.Shared, freeAgent: true);
				talks.NegotiatorLevel = negotiatorLevel;
				offseason.FreeAgentTalks.Add(talks);
			}
		}

		if (hadMinutes)
		{
			if (league.Season.UpcomingGameFor(team) is { } next)
				Lineup.AssignDefaultMinutes(team, next.Date);
			else
				Lineup.AssignDefaultMinutes(team);
		}
	}

	/// <summary>What a free agent signs for during the season (the Negotiator perk brings the salary down).</summary>
	public static (int Years, decimal Salary) InSeasonAsk(Player player, int negotiatorLevel = 0) =>
		(player.Age <= TwoYearDealMaxAge ? 2 : 1, ContractManager.InSeasonAskingSalary(player, negotiatorLevel));

	/// <summary>How <paramref name="team"/> would fit his in-season ask under the cap, or null if it can't.</summary>
	public static SigningMethod? HowToSign(Team team, Player player, int negotiatorLevel = 0) =>
		SalaryCap.HowToSign(team, player, InSeasonAsk(player, negotiatorLevel).Salary);

	/// <summary>
	/// Signs a free agent to <paramref name="team"/> at his in-season asking contract (it must fit under the cap
	/// rules: cap space, the Mid-Level Exception or a minimum deal). He starts with no minutes.
	/// </summary>
	public static void Sign(League league, Team team, Player player, int negotiatorLevel = 0)
	{
		if (team.Roster.Count >= FreeAgencyManager.MaxRosterSize)
			throw new InvalidOperationException("The roster is full.");
		if (HowToSign(team, player, negotiatorLevel) is not { } method)
			throw new InvalidOperationException("His contract doesn't fit under the cap.");
		if (!league.FreeAgents.Remove(player))
			throw new InvalidOperationException("He isn't a free agent.");

		var (years, salary) = InSeasonAsk(player, negotiatorLevel);
		SalaryCap.RecordSigning(team, method, salary);
		player.ContractYearsRemaining = years;
		player.Salary = salary;
		player.AssignedMinutes = 0;
		team.Roster.Add(player);
	}

	/// <summary>Adds made-up free agents until the pool has at least <paramref name="target"/> players.</summary>
	public static void TopUpFreeAgentPool(League league, Random random, int target = PoolTarget)
	{
		while (league.FreeAgents.Count < target)
			league.FreeAgents.Add(GenerateFreeAgent(random));
	}

	/// <summary>
	/// A made-up free agent: either a young player who didn't quite make a roster, or a veteran who's still
	/// decent but has declined a long way from his prime (his made-up career shows the better years).
	/// </summary>
	public static Player GenerateFreeAgent(Random random)
	{
		var positions = Enum.GetValues<Position>();
		var position = positions[random.Next(positions.Length)];

		int age, overall, experience;
		if (random.NextDouble() < YoungShare)
		{
			age = random.Next(YoungMinAge, YoungMaxAge + 1);
			overall = random.Next(YoungMinOverall, YoungMaxOverall + 1);
			experience = Math.Min(age - 19, random.Next(0, 3));
		}
		else
		{
			age = random.Next(VeteranMinAge, VeteranMaxAge + 1);
			overall = random.Next(VeteranMinOverall, VeteranMaxOverall + 1);
			experience = age - random.Next(19, 23);
		}

		var player = PlayerFactory.GenerateProspect(position, overall, age, random);
		player.YearsOfExperience = experience;
		player.ContractYearsRemaining = 0;
		CareerHistoryGenerator.Generate(player, random);
		return player;
	}
}
