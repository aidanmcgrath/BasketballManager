using System;
using System.Collections.Generic;

/// <summary>Upgrades the user (head coach) can buy with the points they earn by leveling up.</summary>
public enum CoachPerk
{
	OffensiveGuru,
	DefensiveGuru,
	ScoutMaster,
	Medic,
	Negotiator,
	PersonalityHire,
}

/// <summary>
/// What each perk does at each level (0 = not unlocked, up to <see cref="MaxLevel"/>), plus the names and
/// descriptions shown on the Coach screen. Simulation code reads the effects from here, passing the team's
/// head coach (null for AI teams, which have no perks).
/// </summary>
public static class CoachPerks
{
	public const int MaxLevel = 3;

	// Index = perk level (0-3).

	/// <summary>Offensive / Defensive Guru: strategy edges are worth this much more (and penalties this much less).</summary>
	private static readonly double[] StrategyBoost = { 0, 0.10, 0.25, 0.50 };

	/// <summary>Medic: share of injury risk removed.</summary>
	private static readonly double[] InjuryReduction = { 0, 0.15, 0.30, 0.50 };

	/// <summary>Scout Master: how much of the scouts' error remains in the user's estimate, and how wide the shown range is.</summary>
	private static readonly double[] ScoutingErrorFactor = { 1.0, 0.65, 0.40, 0.15 };
	private static readonly double[] ScoutingRangeFactor = { 1.0, 0.80, 0.60, 0.40 };

	/// <summary>The Negotiator: extra offers per negotiation, and how much lower a player's hidden minimum is.</summary>
	private static readonly int[] ExtraOffers = { 0, 0, 1, 2 };
	private static readonly double[] MinimumDiscount = { 0, 0.02, 0.05, 0.08 };

	/// <summary>
	/// Personality Hire: morale gains are this much bigger, and morale losses this much smaller. For a team
	/// winning half its games, that's roughly +8 / +16 / +25 morale over a season for players getting the
	/// minutes they want (worth about +0.25 / +0.5 / +0.75 team overall by season's end): worth having, but it
	/// can't paper over a losing team or a bad rotation.
	/// </summary>
	private static readonly double[] MoraleSwing = { 0, 0.08, 0.16, 0.25 };

	public static string DisplayName(this CoachPerk perk) => perk switch
	{
		CoachPerk.OffensiveGuru => "Offensive Guru",
		CoachPerk.DefensiveGuru => "Defensive Guru",
		CoachPerk.ScoutMaster => "Scout Master",
		CoachPerk.Medic => "Medic",
		CoachPerk.Negotiator => "The Negotiator",
		CoachPerk.PersonalityHire => "Personality Hire",
		_ => perk.ToString(),
	};

	public static string Description(this CoachPerk perk) => perk switch
	{
		CoachPerk.OffensiveGuru => "Your offensive game plans hit harder. Every offensive strategy's edge is boosted, and a poor fit hurts less.",
		CoachPerk.DefensiveGuru => "Your defensive schemes are sharper. Every defensive strategy's edge is boosted, and a poor fit hurts less.",
		CoachPerk.ScoutMaster => "Your scouts know the draft class better: more accurate estimates and narrower overall ranges for prospects.",
		CoachPerk.Medic => "A better training staff keeps your players healthy: fewer injuries for your team.",
		CoachPerk.Negotiator => "Players are easier to sign: they'll settle for less, and later levels give you extra offers.",
		CoachPerk.PersonalityHire => "Your players like playing for you: their morale rises faster after wins and good minutes, and drops less after losses.",
		_ => "",
	};

	/// <summary>
	/// What the perk does at <paramref name="level"/> (1-3), in words rather than numbers: "Slightly", then
	/// "Moderately", then "Significantly" (the exact effects stay hidden). The Negotiator's extra offers are
	/// still spelled out, since they're a count rather than a size.
	/// </summary>
	public static string LevelEffect(this CoachPerk perk, int level)
	{
		string amount = Amount(level);
		return perk switch
		{
			CoachPerk.OffensiveGuru => $"{amount} stronger offense",
			CoachPerk.DefensiveGuru => $"{amount} stronger defense",
			CoachPerk.ScoutMaster => $"{amount} improved scouting",
			CoachPerk.Medic => $"{amount} fewer injuries",
			CoachPerk.PersonalityHire => $"{amount} better team morale",
			CoachPerk.Negotiator => level switch
			{
				1 => $"{amount} better odds of a deal",
				2 => $"+1 offer, {amount.ToLowerInvariant()} better odds",
				_ => $"+2 offers, {amount.ToLowerInvariant()} better odds",
			},
			_ => "",
		};
	}

	/// <summary>How big a perk level's effect is, in words: Slightly (1), Moderately (2), Significantly (3).</summary>
	private static string Amount(int level) => level switch
	{
		<= 1 => "Slightly",
		2 => "Moderately",
		_ => "Significantly",
	};

	private static int LevelOf(Coach? coach, CoachPerk perk) => coach?.PerkLevel(perk) ?? 0;

	// ---------------------------------------------------------------------
	// Effects
	// ---------------------------------------------------------------------

	/// <summary>
	/// A strategy's value (points per game) after the coach's Guru perk: an edge grows by the boost,
	/// and a penalty shrinks by the same factor. 0 stays 0 (Balanced / Man-to-Man are always neutral).
	/// </summary>
	public static double BoostOffense(Coach? coach, double points) =>
		Boost(points, StrategyBoost[LevelOf(coach, CoachPerk.OffensiveGuru)]);

	public static double BoostDefense(Coach? coach, double points) =>
		Boost(points, StrategyBoost[LevelOf(coach, CoachPerk.DefensiveGuru)]);

	private static double Boost(double points, double boost) =>
		points >= 0 ? points * (1 + boost) : points / (1 + boost);

	/// <summary>
	/// Personality Hire: a morale change after a game, scaled up if it's a gain and down if it's a loss.
	/// No effect without the perk (and AI coaches have no perks).
	/// </summary>
	public static double AdjustMoraleChange(Coach? coach, double change)
	{
		double swing = MoraleSwing[LevelOf(coach, CoachPerk.PersonalityHire)];
		return change >= 0 ? change * (1 + swing) : change * (1 - swing);
	}

	/// <summary>Multiplier on a player's injury chance (1 = no Medic perk).</summary>
	public static double InjuryRiskMultiplier(Coach? coach) =>
		1 - InjuryReduction[LevelOf(coach, CoachPerk.Medic)];

	/// <summary>Scout Master: (share of the scouting error left, share of the range width shown).</summary>
	public static (double ErrorFactor, double RangeFactor) Scouting(int level) =>
		(ScoutingErrorFactor[level], ScoutingRangeFactor[level]);

	/// <summary>The Negotiator: extra offers allowed in a negotiation.</summary>
	public static int NegotiatorExtraOffers(int level) => ExtraOffers[level];

	/// <summary>The Negotiator: how much lower (as a share) a player's hidden minimum is.</summary>
	public static double NegotiatorMinimumDiscount(int level) => MinimumDiscount[level];
}

/// <summary>A chunk of coach XP and what it was for, e.g. (100, "Win vs Lakers").</summary>
public record XpAward(int Amount, string Reason);

/// <summary>
/// How the user earns coach XP and how much each level takes.
///
/// Every game earns XP, a win about twice as much as a loss; postseason games are worth 5x as much.
/// Milestones (earning a playoff seed, winning a series, the title) give big one-time bonuses.
/// Each level takes <see cref="LevelGrowth"/>x the XP of the one before, so leveling slows down over time.
/// </summary>
public static class CoachXp
{
	public const int RegularSeasonWin = 100;
	public const int RegularSeasonLoss = 50;
	public const int PostseasonWin = 5 * RegularSeasonWin;
	public const int PostseasonLoss = 5 * RegularSeasonLoss;

	/// <summary>Finishing in the top 6, or winning a play-in spot (seeds 7-8).</summary>
	public const int PlayoffBerth = 750;

	/// <summary>XP for winning a series in each round (winning the Finals is the championship).</summary>
	public static int SeriesWin(PlayoffRound round) => round switch
	{
		PlayoffRound.FirstRound => 1000,
		PlayoffRound.ConferenceSemifinals => 1500,
		PlayoffRound.ConferenceFinals => 2500,
		PlayoffRound.Finals => 5000,
		_ => 0,
	};

	/// <summary>XP needed to go from level 1 to level 2.</summary>
	private const double FirstLevelXp = 1000;

	/// <summary>Each level needs this many times the XP of the previous one.</summary>
	private const double LevelGrowth = 1.35;

	/// <summary>XP needed to go from <paramref name="level"/> to the next level (rounded to 50).</summary>
	public static int XpToNextLevel(int level) =>
		(int)(Math.Round(FirstLevelXp * Math.Pow(LevelGrowth, level - 1) / 50) * 50);

	/// <summary>Total XP needed to reach <paramref name="level"/> (0 for level 1).</summary>
	public static int TotalXpForLevel(int level)
	{
		int total = 0;
		for (int l = 1; l < level; l++)
			total += XpToNextLevel(l);
		return total;
	}

	/// <summary>The level a coach with <paramref name="totalXp"/> has reached (starts at 1).</summary>
	public static int LevelFor(int totalXp)
	{
		int level = 1;
		int needed = XpToNextLevel(1);
		while (totalXp >= needed)
		{
			totalXp -= needed;
			level++;
			needed = XpToNextLevel(level);
		}
		return level;
	}
}
