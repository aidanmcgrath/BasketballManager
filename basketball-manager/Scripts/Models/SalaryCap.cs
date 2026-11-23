using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Salary still owed to a released player. It counts against the cap until it runs out.</summary>
public class DeadContract
{
	public string PlayerName { get; }
	public decimal Salary { get; }

	/// <summary>Seasons it still counts (including the current one during the season).</summary>
	public int YearsRemaining { get; set; }

	public DeadContract(string playerName, decimal salary, int yearsRemaining)
	{
		PlayerName = playerName;
		Salary = salary;
		YearsRemaining = yearsRemaining;
	}
}

/// <summary>How a team fits a free agent's salary under the cap rules.</summary>
public enum SigningMethod
{
	/// <summary>The team is under the cap by at least his salary.</summary>
	CapSpace,

	/// <summary>The Mid-Level Exception (non-taxpayer or taxpayer).</summary>
	MidLevel,

	/// <summary>A minimum contract, which any team can offer.</summary>
	Minimum,
}

/// <summary>
/// The salary cap, modeled on the modern NBA's (2023 CBA, 2025-26 figures). It's a soft cap:
///   - Cap space: a team under the cap can sign free agents up to the cap.
///   - Over the cap, free agents can only be signed with an exception: the Mid-Level Exception (the
///     non-taxpayer MLE if the team stays under the first apron, the smaller taxpayer MLE if it stays under
///     the second apron, none above it; one per season, and it can be split between players) or a minimum
///     contract (any team, any time).
///   - Bird rights: teams can always re-sign their own players (contract extensions), and draft picks sign
///     rookie-scale deals, whatever the payroll.
///   - Trades: a team that ends up over the cap must match salaries. Below the first apron it can take back
///     up to 200% + $250K of what it sends (small salaries), sent + $7.5M (mid), or 125% + $250K (large);
///     over the first apron, 110%; over the second apron, no more than it sends, and it can't combine
///     salaries to take back one bigger contract.
///   - Luxury tax: payroll over the tax line is taxed at climbing rates (shown, as a bill).
///   - Released players' salaries stay on the cap until their contracts run out (dead money).
///   - Max contracts: 25% / 30% / 35% of the cap by years in the league; minimums rise with experience.
///
/// The game's salaries run a little richer than the real league's, so every dollar figure is the 2025-26
/// figure scaled to a $175M cap (the real cap was $154.6M). The ratios between them are the real ones.
/// </summary>
public static class SalaryCap
{
	private const decimal RealCap = 154.647m;
	public const decimal Cap = 175.0m;
	private static decimal Scale(decimal realMillions) => Math.Round(realMillions * Cap / RealCap, 1);

	public static readonly decimal TaxLine = Scale(187.895m);
	public static readonly decimal FirstApron = Scale(195.945m);
	public static readonly decimal SecondApron = Scale(207.824m);
	public static readonly decimal Floor = Scale(139.182m);
	public static readonly decimal NonTaxpayerMidLevel = Scale(14.104m);
	public static readonly decimal TaxpayerMidLevel = Scale(5.685m);

	// Trade salary matching (2023 CBA thresholds, scaled from the 2023-24 cap of $136.0M).
	private static decimal TradeScale(decimal millions) => Math.Round(millions * Cap / 136.021m, 2);
	private static readonly decimal TradeSmallLimit = TradeScale(7.5m);
	private static readonly decimal TradeLargeLimit = TradeScale(29.0m);
	private static readonly decimal TradeBuffer = TradeScale(0.25m);
	private static readonly decimal TradeMidAllowance = TradeScale(7.5m);

	/// <summary>Luxury tax brackets: each this wide, taxed at these rates per dollar (then +0.50 per further bracket).</summary>
	private static readonly decimal TaxBracket = Scale(5.168m);
	private static readonly decimal[] TaxRates = { 1.5m, 1.75m, 2.5m, 3.25m };

	/// <summary>Minimum salaries by years in the league (0 to 10+), 2025-26.</summary>
	private static readonly decimal[] RealMinimums = { 1.273m, 2.049m, 2.297m, 2.379m, 2.462m, 2.667m, 2.872m, 3.077m, 3.282m, 3.303m, 3.634m };

	public static decimal MinimumSalary(int yearsOfExperience) =>
		Scale(RealMinimums[Math.Clamp(yearsOfExperience, 0, RealMinimums.Length - 1)]);

	public static decimal MinimumSalary(Player player) => MinimumSalary(player.YearsOfExperience);

	/// <summary>The most a player can be paid: 25% of the cap (0-6 years), 30% (7-9) or 35% (10+).</summary>
	public static decimal MaxSalary(Player player) => Math.Round(Cap * (player.YearsOfExperience switch
	{
		<= 6 => 0.25m,
		<= 9 => 0.30m,
		_ => 0.35m,
	}), 1);

	/// <summary>Keeps a salary between the player's minimum and maximum.</summary>
	public static decimal ClampSalary(Player player, decimal salary) =>
		Math.Clamp(salary, MinimumSalary(player), MaxSalary(player));

	// ---------------------------------------------------------------------
	// Payroll
	// ---------------------------------------------------------------------

	/// <summary>
	/// What counts against the cap: every rostered player under contract (expired deals in the offseason
	/// don't count) plus dead money from released players.
	/// </summary>
	public static decimal Payroll(Team team) =>
		team.Roster.Where(p => p.ContractYearsRemaining > 0).Sum(p => p.Salary)
		+ team.DeadMoney.Where(d => d.YearsRemaining > 0).Sum(d => d.Salary);

	public static decimal DeadMoney(Team team) => team.DeadMoney.Where(d => d.YearsRemaining > 0).Sum(d => d.Salary);

	public static decimal CapSpace(Team team) => Math.Max(0, Cap - Payroll(team));

	/// <summary>The luxury tax bill for a payroll (0 under the tax line).</summary>
	public static decimal LuxuryTax(decimal payroll)
	{
		decimal over = payroll - TaxLine;
		decimal tax = 0;
		for (int bracket = 0; over > 0; bracket++)
		{
			decimal rate = bracket < TaxRates.Length ? TaxRates[bracket] : TaxRates[^1] + 0.5m * (bracket - TaxRates.Length + 1);
			decimal amount = Math.Min(over, TaxBracket);
			tax += amount * rate;
			over -= amount;
		}
		return Math.Round(tax, 1);
	}

	/// <summary>e.g. "Under the cap", "Over the tax", "Over the second apron".</summary>
	public static string Status(Team team)
	{
		decimal payroll = Payroll(team);
		return payroll > SecondApron ? "Over the second apron"
			: payroll > FirstApron ? "Over the first apron"
			: payroll > TaxLine ? "Over the luxury tax"
			: payroll > Cap ? "Over the cap"
			: payroll < Floor ? "Under the salary floor"
			: "Under the cap";
	}

	// ---------------------------------------------------------------------
	// Signing free agents
	// ---------------------------------------------------------------------

	/// <summary>
	/// The Mid-Level Exception left to the team if it signs someone for <paramref name="salary"/>: the
	/// non-taxpayer MLE if it would stay under the first apron, the taxpayer MLE under the second, else none.
	/// </summary>
	public static decimal MidLevelRemaining(Team team, decimal salary = 0)
	{
		decimal after = Payroll(team) + salary;
		decimal mle = after <= FirstApron ? NonTaxpayerMidLevel : after <= SecondApron ? TaxpayerMidLevel : 0;
		return Math.Max(0, mle - team.MidLevelUsed);
	}

	/// <summary>How the team could sign <paramref name="player"/> for <paramref name="salary"/>, or null if it can't.</summary>
	public static SigningMethod? HowToSign(Team team, Player player, decimal salary)
	{
		if (Payroll(team) + salary <= Cap)
			return SigningMethod.CapSpace;
		if (salary <= MinimumSalary(player))
			return SigningMethod.Minimum;
		if (salary <= MidLevelRemaining(team, salary))
			return SigningMethod.MidLevel;
		return null;
	}

	/// <summary>The biggest salary the team can currently offer <paramref name="player"/> (cap space, MLE or his minimum).</summary>
	public static decimal MaxOffer(Team team, Player player)
	{
		decimal best = Math.Max(CapSpace(team), MinimumSalary(player));
		// The MLE, as long as the signing keeps the team under the apron that allows it.
		decimal payroll = Payroll(team);
		foreach (var (mle, apron) in new[] { (NonTaxpayerMidLevel, FirstApron), (TaxpayerMidLevel, SecondApron) })
		{
			decimal left = Math.Max(0, mle - team.MidLevelUsed);
			best = Math.Max(best, Math.Min(left, apron - payroll));
		}
		return Math.Min(Math.Round(best, 1, MidpointRounding.ToZero), MaxSalary(player));
	}

	/// <summary>Records a signing: salary signed with the Mid-Level Exception uses it up.</summary>
	public static void RecordSigning(Team team, SigningMethod method, decimal salary)
	{
		if (method == SigningMethod.MidLevel)
			team.MidLevelUsed += salary;
	}

	/// <summary>Why a signing doesn't fit, for messages.</summary>
	public static string CantSignReason(Team team, Player player) =>
		$"Over the cap, you can only offer up to {ContractNegotiation.Money(MaxOffer(team, player))} " +
		$"(your Mid-Level Exception or his minimum of {ContractNegotiation.Money(MinimumSalary(player))}).";

	// ---------------------------------------------------------------------
	// Trades
	// ---------------------------------------------------------------------

	/// <summary>
	/// True if the team can send <paramref name="outgoing"/> and take back <paramref name="incoming"/> under the
	/// salary-matching rules. Teams taking back no more than they send, or staying under the cap, are always fine.
	/// </summary>
	public static bool TradeWorks(Team team, IReadOnlyCollection<Player> outgoing, IReadOnlyCollection<Player> incoming)
	{
		decimal sent = outgoing.Sum(p => p.Salary);
		decimal received = incoming.Sum(p => p.Salary);
		decimal after = Payroll(team) - sent + received;

		// Over the second apron, salaries can't be combined: no incoming contract bigger than any one sent.
		if (after > SecondApron && outgoing.Count > 1 && incoming.Count > 0
			&& incoming.Max(p => p.Salary) > outgoing.Max(p => p.Salary))
			return false;
		if (received <= sent)
			return true;

		if (after <= Cap)
			return true;
		if (after > SecondApron)
			return false; // can't take back more than it sends (and can't aggregate)
		if (after > FirstApron)
			return received <= sent * 1.10m;
		return received <= MatchingAllowance(sent);
	}

	/// <summary>The most salary a team under the first apron can take back for <paramref name="sent"/>.</summary>
	public static decimal MatchingAllowance(decimal sent) =>
		sent <= TradeSmallLimit ? 2 * sent + TradeBuffer
		: sent <= TradeLargeLimit ? sent + TradeMidAllowance
		: 1.25m * sent + TradeBuffer;

	/// <summary>
	/// Brings a team up to the salary floor by paying <paramref name="eligible"/> players more (split evenly,
	/// each up to his max contract, and with <paramref name="maxRaise"/> no more than that share above his
	/// current salary). Stops short if they all hit their limit; the rest of the shortfall is then paid to the
	/// players as a lump sum (as in the NBA), which has no effect in the game. Used for AI teams' new signings,
	/// and for made-up contracts when a league is created.
	/// </summary>
	public static void RaiseToFloor(Team team, IEnumerable<Player> eligible, decimal? maxRaise = null)
	{
		var limits = eligible.Distinct().Where(team.Roster.Contains).Where(p => p.ContractYearsRemaining > 0)
			.ToDictionary(p => p, p => Math.Min(MaxSalary(p), maxRaise is { } raise ? Math.Round(p.Salary * (1 + raise), 1) : decimal.MaxValue));
		while (Payroll(team) < Floor)
		{
			var canRaise = limits.Where(kv => kv.Key.Salary < kv.Value).Select(kv => kv.Key).ToList();
			if (canRaise.Count == 0)
				return;
			decimal share = Math.Ceiling((Floor - Payroll(team)) / canRaise.Count * 10) / 10;
			foreach (var player in canRaise)
				player.Salary = Math.Min(limits[player], player.Salary + share);
		}
	}

	/// <summary>Dead money runs down a season at a time (called when contracts tick over in the offseason).</summary>
	public static void AdvanceDeadMoney(IEnumerable<Team> teams)
	{
		foreach (var team in teams)
		{
			foreach (var dead in team.DeadMoney)
				dead.YearsRemaining = Math.Max(0, dead.YearsRemaining - 1);
			team.DeadMoney.RemoveAll(d => d.YearsRemaining == 0);
		}
	}
}
