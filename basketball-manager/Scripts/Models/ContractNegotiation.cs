using System;
using System.Globalization;

public enum NegotiationStatus
{
	/// <summary>Still talking.</summary>
	Open,

	/// <summary>Agreed to an extension.</summary>
	Signed,

	/// <summary>Walked away or ran out of offers; heading to free agency.</summary>
	Refused,

	/// <summary>The user chose not to re-sign him.</summary>
	Released,

	/// <summary>Free agency only: another team signed him while talks were going on.</summary>
	SignedElsewhere,
}

/// <summary>How a player reacted to an offer.</summary>
public enum OfferReaction
{
	Accepted,

	/// <summary>Nearly there; he comes down a fair way.</summary>
	Close,

	/// <summary>A reasonable offer, but not enough; he comes down a little.</summary>
	Countered,

	/// <summary>Too low to take seriously, but not insulting.</summary>
	Lowball,

	/// <summary>Insulting: his asking price goes up.</summary>
	Insulted,

	/// <summary>So insulting he ends negotiations on the spot.</summary>
	WalkedAway,
}

/// <summary>
/// Contract talks with one of the user's players whose contract has expired.
///
/// The player asks for a number of years and a salary. Secretly, he'd accept somewhat less (his
/// minimum). An offer's value is its salary, minus a penalty for each year it differs from what he
/// asked for. Offers at or above his minimum are accepted; offers in between get a counter (his asking
/// price comes down part of the way); very low offers offend him (his price goes up), and extremely low
/// ones end talks immediately. The user gets three offers (more with the coach's Negotiator perk, which
/// also lowers his minimum).
/// </summary>
public class ContractNegotiation
{
	public const int MaxOffers = 3;
	public const int MinYears = 1;
	public const int MaxYears = 5;
	public const decimal MinSalary = 1.1m;
	public const decimal MaxSalary = 60.0m;

	/// <summary>Each year an offer differs from the asked length counts as this share of his original asking salary.</summary>
	public const double YearMismatchPenalty = 0.07;

	// Offer value as a share of the original asking salary.
	private const double WalkAwayBelow = 0.50;
	private const double InsultedBelow = 0.70;
	private const double LowballBelow = 0.82;

	/// <summary>Within this share of his minimum counts as "close".</summary>
	private const double CloseWithin = 0.05;

	/// <summary>Share of the gap between his ask and the offer he gives up after a close / reasonable offer.</summary>
	private const double CloseConcession = 0.40;
	private const double CounterConcession = 0.20;

	/// <summary>How much an insult raises his asking price and his minimum.</summary>
	private const double InsultRaise = 1.05;

	public Player Player { get; }

	/// <summary>True for a free agent the user is trying to sign (rather than one of their own players).</summary>
	public bool IsFreeAgent { get; init; }

	/// <summary>The team that signed him instead, if <see cref="NegotiationStatus.SignedElsewhere"/>.</summary>
	public Team? SignedWith { get; private set; }

	/// <summary>Years he wants.</summary>
	public int AskingYears { get; }

	/// <summary>Salary he's currently asking for (comes down with good offers, goes up with insults).</summary>
	public decimal AskingSalary { get; private set; }

	/// <summary>What he asked for at the start.</summary>
	public decimal OriginalAskingSalary { get; }

	/// <summary>Hidden: the lowest offer value he'll accept.</summary>
	public decimal MinimumSalary { get; private set; }

	public int OffersMade { get; private set; }

	/// <summary>
	/// The user's Negotiator perk level (0-3). Not saved with the negotiation: it's kept in sync with the
	/// coach, so upgrading the perk mid-negotiation helps right away.
	/// </summary>
	public int NegotiatorLevel { get; set; }

	/// <summary>Offers the user gets in these talks (3, plus any from the Negotiator perk).</summary>
	public int OffersAllowed => MaxOffers + CoachPerks.NegotiatorExtraOffers(NegotiatorLevel);
	public int OffersLeft => Math.Max(0, OffersAllowed - OffersMade);

	/// <summary>The lowest offer value he'll actually take, after the Negotiator perk.</summary>
	private decimal EffectiveMinimum =>
		Math.Max(MinSalary, MinimumSalary * (1 - (decimal)CoachPerks.NegotiatorMinimumDiscount(NegotiatorLevel)));

	public NegotiationStatus Status { get; private set; } = NegotiationStatus.Open;

	public int? SignedYears { get; private set; }
	public decimal? SignedSalary { get; private set; }

	/// <summary>His reaction to the latest offer, and what he said.</summary>
	public OfferReaction? LastReaction { get; private set; }
	public string? LastResponse { get; private set; }

	public ContractNegotiation(Player player, int askingYears, decimal askingSalary, decimal minimumSalary)
	{
		Player = player;
		AskingYears = askingYears;
		AskingSalary = OriginalAskingSalary = askingSalary;
		MinimumSalary = minimumSalary;
	}

	/// <summary>Restores a negotiation from a save.</summary>
	public static ContractNegotiation Restore(Player player, int askingYears, decimal originalAsk, decimal currentAsk,
		decimal minimum, int offersMade, NegotiationStatus status, int? signedYears, decimal? signedSalary,
		OfferReaction? lastReaction, string? lastResponse, bool isFreeAgent = false, Team? signedWith = null) =>
		new(player, askingYears, originalAsk, minimum)
		{
			IsFreeAgent = isFreeAgent,
			SignedWith = signedWith,
			AskingSalary = currentAsk,
			OffersMade = offersMade,
			Status = status,
			SignedYears = signedYears,
			SignedSalary = signedSalary,
			LastReaction = lastReaction,
			LastResponse = lastResponse,
		};

	public bool IsOpen => Status == NegotiationStatus.Open;

	/// <summary>What an offer is worth to him: the salary, less a penalty for each year off from what he asked for.</summary>
	public decimal ValueOf(int years, decimal salary) =>
		salary - (decimal)YearMismatchPenalty * OriginalAskingSalary * Math.Abs(years - AskingYears);

	/// <summary>Makes an offer and records his reaction. If he accepts, the new contract is signed on the spot.</summary>
	public OfferReaction MakeOffer(int years, decimal salary)
	{
		if (!IsOpen)
			throw new InvalidOperationException("This negotiation is over.");

		years = Math.Clamp(years, MinYears, MaxYears);
		// Within his league minimum and the max contract for his experience.
		salary = SalaryCap.ClampSalary(Player, Math.Round(salary, 1));
		OffersMade++;

		decimal value = ValueOf(years, salary);
		double ratio = (double)(value / OriginalAskingSalary);
		string yearsNote = years == AskingYears ? "" : $" over {YearsText(AskingYears)}";

		OfferReaction reaction;
		string response;
		if (value >= EffectiveMinimum)
		{
			reaction = OfferReaction.Accepted;
			response = IsFreeAgent
				? "You've got a deal, Coach! I can't wait to get started."
				: "You've got a deal, Coach! I'm happy to be staying.";
			Status = NegotiationStatus.Signed;
			SignedYears = years;
			SignedSalary = salary;
			Player.ContractYearsRemaining = years;
			Player.Salary = salary;
		}
		else if (ratio < WalkAwayBelow)
		{
			reaction = OfferReaction.WalkedAway;
			response = IsFreeAgent
				? "Is this a joke? I'm done talking. I'll find a team that actually wants me."
				: "Is this a joke? I'm done talking. See you in free agency.";
			Status = NegotiationStatus.Refused;
		}
		else if (ratio < InsultedBelow)
		{
			reaction = OfferReaction.Insulted;
			AskingSalary = RoundSalary(AskingSalary * (decimal)InsultRaise);
			MinimumSalary = Math.Min(AskingSalary, MinimumSalary * (decimal)InsultRaise);
			response = $"Honestly, that's insulting. My price just went up: {Money(AskingSalary)} a year{yearsNote}.";
		}
		else if (ratio < LowballBelow)
		{
			reaction = OfferReaction.Lowball;
			response = $"Come on, Coach. You know I'm worth a lot more than that. I'm asking for {Money(AskingSalary)}{yearsNote}.";
		}
		else
		{
			bool close = (double)(value / EffectiveMinimum) >= 1 - CloseWithin;
			reaction = close ? OfferReaction.Close : OfferReaction.Countered;
			ComeDown(value, close ? CloseConcession : CounterConcession);
			response = close
				? $"We're close. Get me to {Money(AskingSalary)}{yearsNote} and we have a deal."
				: $"That's not quite what I had in mind. I could do {Money(AskingSalary)} a year{yearsNote}.";
		}

		if (Status == NegotiationStatus.Open && OffersLeft == 0)
		{
			Status = NegotiationStatus.Refused;
			response += IsFreeAgent
				? " Actually... I think I'll take my talents elsewhere."
				: " Actually... I think it's time I test free agency.";
		}

		LastReaction = reaction;
		LastResponse = response;
		return reaction;
	}

	/// <summary>The user lets him go without a deal.</summary>
	public void Release()
	{
		if (IsOpen)
			Status = NegotiationStatus.Released;
	}

	/// <summary>Free agency: another team swooped in while talks were still open.</summary>
	public void SignElsewhere(Team team, int years, decimal salary)
	{
		if (!IsOpen)
			return;
		Status = NegotiationStatus.SignedElsewhere;
		SignedWith = team;
		SignedYears = years;
		SignedSalary = salary;
		Player.ContractYearsRemaining = years;
		Player.Salary = salary;
		LastResponse = (LastResponse is null ? "" : LastResponse + " ") +
			$"...Sorry, Coach. The {team.Name} just made me an offer I couldn't turn down.";
	}

	/// <summary>Lowers his ask part of the way toward the offer, but never below what he'd actually accept.</summary>
	private void ComeDown(decimal offerValue, double share)
	{
		decimal lowered = AskingSalary - (AskingSalary - offerValue) * (decimal)share;
		AskingSalary = RoundSalary(Math.Max(lowered, Math.Ceiling(EffectiveMinimum * 10) / 10));
	}

	private static decimal RoundSalary(decimal salary) => Math.Round(salary, 1, MidpointRounding.AwayFromZero);

	public static string Money(decimal salary) => $"${salary.ToString("0.0", CultureInfo.InvariantCulture)}M";

	public static string YearsText(int years) => years == 1 ? "1 year" : $"{years} years";
}
