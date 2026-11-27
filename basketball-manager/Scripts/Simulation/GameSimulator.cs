using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// First-pass game simulation. Only player overall and assigned minutes affect who wins;
/// individual ratings are ignored for now.
///
/// 1. Team strength = minutes-weighted average overall of players with more than 0 minutes.
/// 2. Expected margin = strength difference x <see cref="MarginPerOverallPoint"/> + home court.
///    Each team's score is drawn around that with randomness (a shared "pace" swing plus an
///    independent swing per team), so the better team usually but not always wins.
/// 3. Ties go to 5-minute overtime periods until someone wins.
/// 4. Each team's final score is broken down into made/missed shots and free throws, then
///    shots, rebounds, assists, etc. are handed out to players. Players with more minutes and
///    higher overalls get bigger shares; position shapes who gets rebounds, assists and threes.
/// </summary>
public static class GameSimulator
{
	// --- Final score ---

	private const double LeagueAveragePoints = 114.0;

	/// <summary>
	/// Expected point margin per point of team-strength difference. With the randomness below,
	/// a team 2 overall points better wins roughly 65% of neutral-court games.
	/// </summary>
	private const double MarginPerOverallPoint = 2.5;

	/// <summary>Home teams win ~56% of games between equal teams, close to the real NBA.</summary>
	private const double HomeCourtAdvantage = 2.0;

	/// <summary>Game-wide tempo swing applied to both teams (fast games are high-scoring for both).</summary>
	private const double PaceStdDev = 6.0;

	/// <summary>Independent swing per team (hot/cold shooting nights).</summary>
	private const double TeamScoreStdDev = 9.0;

	private const int MinScore = 70;

	/// <summary>
	/// Real close games often get forced to overtime late (fouling, final possessions), so a
	/// regulation finish within this many points has a chance of being turned into a tie.
	/// Brings the overtime rate up to ~6%, like the NBA.
	/// </summary>
	private const int CloseGameMargin = 2;
	private const double CloseGameOvertimeChance = 0.25;

	private const int OvertimeMinutes = 5;
	private const double OvertimeMeanPoints = 10.5;
	private const double OvertimeStdDev = 3.5;
	private const int PlayersOnCourt = 5;

	// --- Box score shape (league-average style numbers) ---

	private const double FreeThrowsMadeMean = 17, FreeThrowsMadeStdDev = 4;
	private const double ThreesMadeMean = 12.5, ThreesMadeStdDev = 3.5;
	private const double ThreePointPctMean = 0.36, ThreePointPctStdDev = 0.05;
	private const double TwoPointPctMean = 0.53, TwoPointPctStdDev = 0.05;
	private const double FreeThrowPctMean = 0.78, FreeThrowPctStdDev = 0.06;
	private const double AssistRateMean = 0.62, AssistRateStdDev = 0.07;   // share of made shots that are assisted
	private const double TurnoversMean = 13.5, TurnoversStdDev = 3.5;
	private const double OffensiveReboundRateMean = 0.22, OffensiveReboundRateStdDev = 0.04;
	private const double CreditedDefensiveReboundShare = 0.88;              // the rest are uncredited team rebounds
	private const double StealShareOfTurnoversMean = 0.55, StealShareOfTurnoversStdDev = 0.08;
	private const double BlocksMean = 5, BlocksStdDev = 2;

	// How strongly overall affects a player's share of shots: share x e^((OVR - 75) / this).
	// At 20, a 95 gets ~2.7x the shots per minute of a 75.
	private const double OverallUsageScale = 24.0;

	// Assists lean on overall half as much as shots do.
	private const double OverallAssistScale = 40.0;

	// Most of a team's shots / free throws / assists / turnovers one player can take in a game. Real
	// high-usage stars take about 30% of their team's shots, which keeps scoring leaders in the low-to-mid 30s
	// and assist leaders around 10-12, however lopsided the roster.
	private const double MaxShotShare = 0.27;
	private const double MaxFreeThrowShare = 0.30;
	private const double MaxAssistShare = 0.42;
	private const double MaxTurnoverShare = 0.30;

	/// <summary>Per-game random swing in each player's involvement (hot/cold nights).</summary>
	private const double PlayerGameNoiseStdDev = 0.3;

	private static readonly Dictionary<Position, double> ThreePointTendency = new()
	{
		[Position.PointGuard] = 1.3, [Position.ShootingGuard] = 1.4, [Position.SmallForward] = 1.1,
		[Position.PowerForward] = 0.7, [Position.Center] = 0.35,
	};

	private static readonly Dictionary<Position, double> TwoPointTendency = new()
	{
		[Position.PointGuard] = 0.9, [Position.ShootingGuard] = 0.9, [Position.SmallForward] = 1.0,
		[Position.PowerForward] = 1.15, [Position.Center] = 1.3,
	};

	private static readonly Dictionary<Position, double> OffensiveReboundTendency = new()
	{
		[Position.PointGuard] = 0.3, [Position.ShootingGuard] = 0.4, [Position.SmallForward] = 0.7,
		[Position.PowerForward] = 1.4, [Position.Center] = 2.0,
	};

	private static readonly Dictionary<Position, double> DefensiveReboundTendency = new()
	{
		[Position.PointGuard] = 0.55, [Position.ShootingGuard] = 0.65, [Position.SmallForward] = 0.9,
		[Position.PowerForward] = 1.25, [Position.Center] = 1.6,
	};

	private static readonly Dictionary<Position, double> AssistTendency = new()
	{
		[Position.PointGuard] = 1.8, [Position.ShootingGuard] = 1.1, [Position.SmallForward] = 0.9,
		[Position.PowerForward] = 0.6, [Position.Center] = 0.5,
	};

	private static readonly Dictionary<Position, double> StealTendency = new()
	{
		[Position.PointGuard] = 1.3, [Position.ShootingGuard] = 1.2, [Position.SmallForward] = 1.1,
		[Position.PowerForward] = 0.8, [Position.Center] = 0.7,
	};

	private static readonly Dictionary<Position, double> BlockTendency = new()
	{
		[Position.PointGuard] = 0.3, [Position.ShootingGuard] = 0.4, [Position.SmallForward] = 0.8,
		[Position.PowerForward] = 1.5, [Position.Center] = 2.2,
	};

	/// <summary>Simulates <paramref name="game"/> and records the result and box scores on it.</summary>
	public static void Simulate(Game game, Random? random = null)
	{
		random ??= Random.Shared;

		// Injured players sit; their minutes are covered by healthy teammates.
		var homeMinutes = Lineup.GetGameMinutes(game.HomeTeam, game.Date);
		var awayMinutes = Lineup.GetGameMinutes(game.AwayTeam, game.Date);

		var homeLines = CreatePlayerLines(homeMinutes);
		var awayLines = CreatePlayerLines(awayMinutes);

		// Strategies: each side's offensive and defensive choices are worth points (roster fit, plus
		// how the defense matches up with the opposing offense) and shape pace and the box score.
		var homeOffense = game.HomeTeam.OffensiveStrategy;
		var awayOffense = game.AwayTeam.OffensiveStrategy;
		var homeDefense = game.HomeTeam.DefensiveStrategy;
		var awayDefense = game.AwayTeam.DefensiveStrategy;

		var homeDefenseStyle = DefensiveStrategies.StyleFor(homeDefense, awayMinutes);
		var awayDefenseStyle = DefensiveStrategies.StyleFor(awayDefense, homeMinutes);
		var homeStyle = OffensiveStrategies.StyleFor(homeOffense, homeMinutes).Against(awayDefenseStyle);
		var awayStyle = OffensiveStrategies.StyleFor(awayOffense, awayMinutes).Against(homeDefenseStyle);

		double homeDefenseMatchup = DefensiveStrategies.MatchupPoints(homeDefense, awayOffense, awayMinutes);
		double awayDefenseMatchup = DefensiveStrategies.MatchupPoints(awayDefense, homeOffense, homeMinutes);
		double homeOffenseFit = OffensiveStrategies.FitPoints(homeOffense, homeMinutes);
		double awayOffenseFit = OffensiveStrategies.FitPoints(awayOffense, awayMinutes);
		double homeDefenseFit = DefensiveStrategies.FitPoints(homeDefense, homeMinutes);
		double awayDefenseFit = DefensiveStrategies.FitPoints(awayDefense, awayMinutes);

		double homeStrategyPoints = homeOffenseFit + homeDefenseFit + homeDefenseMatchup;
		double awayStrategyPoints = awayOffenseFit + awayDefenseFit + awayDefenseMatchup;

		// The user's Guru perks boost their own offense / defense totals (fit + matchup, as shown on the
		// Game Strategy screen). Only the extra value is added, so AI-vs-AI games are unchanged.
		homeStrategyPoints += CoachStrategyBonus(game.HomeTeam.HeadCoach,
			homeOffenseFit - awayDefenseMatchup, homeDefenseFit + homeDefenseMatchup);
		awayStrategyPoints += CoachStrategyBonus(game.AwayTeam.HeadCoach,
			awayOffenseFit - homeDefenseMatchup, awayDefenseFit + awayDefenseMatchup);

		// --- Final score ---
		double strengthDifference = TeamStrength(homeMinutes) - TeamStrength(awayMinutes);
		double expectedMargin = strengthDifference * MarginPerOverallPoint + HomeCourtAdvantage
			+ homeStrategyPoints - awayStrategyPoints;
		double pace = random.NextGaussian(0, PaceStdDev)
			+ homeStyle.PaceChange + awayStyle.PaceChange
			+ homeDefenseStyle.PaceChange + awayDefenseStyle.PaceChange;

		int homeScore = RollScore(LeagueAveragePoints + expectedMargin / 2 + pace, homeStyle.ScoreVariance, random);
		int awayScore = RollScore(LeagueAveragePoints - expectedMargin / 2 + pace, awayStyle.ScoreVariance, random);

		if (homeScore != awayScore
			&& Math.Abs(homeScore - awayScore) <= CloseGameMargin
			&& random.NextDouble() < CloseGameOvertimeChance)
		{
			// The trailing team ties it up late.
			homeScore = awayScore = Math.Max(homeScore, awayScore);
		}

		int overtimes = 0;
		while (homeScore == awayScore)
		{
			overtimes++;
			double overtimeMargin = expectedMargin * OvertimeMinutes / 48.0;
			homeScore += Math.Max(0, (int)Math.Round(random.NextGaussian(OvertimeMeanPoints + overtimeMargin / 2, OvertimeStdDev)));
			awayScore += Math.Max(0, (int)Math.Round(random.NextGaussian(OvertimeMeanPoints - overtimeMargin / 2, OvertimeStdDev)));
		}

		// --- Box scores ---
		AddOvertimeMinutes(homeLines, overtimes);
		AddOvertimeMinutes(awayLines, overtimes);

		var homeNoise = RollPlayerNoise(homeLines, random);
		var awayNoise = RollPlayerNoise(awayLines, random);

		BuildScoringAndPlaymaking(homeLines, homeScore, homeNoise, homeStyle, random);
		BuildScoringAndPlaymaking(awayLines, awayScore, awayNoise, awayStyle, random);

		var homeStats = new TeamGameStats(game.HomeTeam, homeLines);
		var awayStats = new TeamGameStats(game.AwayTeam, awayLines);

		// These depend on what the other team did (their misses, their turnovers).
		BuildReboundsAndDefense(homeStats, awayStats, homeNoise, homeStyle, homeDefenseStyle, random);
		BuildReboundsAndDefense(awayStats, homeStats, awayNoise, awayStyle, awayDefenseStyle, random);

		game.RecordResult(homeStats, awayStats, overtimes);

		// Everyone who played has a chance of getting hurt, more so the more minutes they logged.
		game.Injuries.AddRange(InjurySimulator.RollInjuries(game, random));
	}

	/// <summary>Extra points per game from the coach's Guru perks, given the team's offense and defense totals.</summary>
	private static double CoachStrategyBonus(Coach? coach, double offenseTotal, double defenseTotal) =>
		coach is null ? 0 :
		CoachPerks.BoostOffense(coach, offenseTotal) - offenseTotal
		+ CoachPerks.BoostDefense(coach, defenseTotal) - defenseTotal;

	/// <summary>Strength of <paramref name="team"/> for a game on <paramref name="date"/> (accounts for injuries).</summary>
	public static double TeamStrength(Team team, DateOnly date) => TeamStrength(Lineup.GetGameMinutes(team, date));

	/// <summary>
	/// Minutes-weighted average overall of players who are getting minutes, each adjusted for morale
	/// (happy players play a little above their rating, unhappy ones below it).
	/// </summary>
	private static double TeamStrength(Dictionary<Player, int> gameMinutes)
	{
		var active = gameMinutes.Where(kv => kv.Value > 0).ToList();
		if (active.Count == 0)
			return gameMinutes.Count > 0 ? gameMinutes.Keys.Average(Morale.EffectiveOverall) : 0;

		double totalMinutes = active.Sum(kv => kv.Value);
		return active.Sum(kv => Morale.EffectiveOverall(kv.Key) * kv.Value) / totalMinutes;
	}

	private static int RollScore(double expected, double varianceMultiplier, Random random) =>
		Math.Max(MinScore, (int)Math.Round(random.NextGaussian(expected, TeamScoreStdDev * varianceMultiplier)));

	/// <summary>Box score lines for players with minutes. Players at 0 minutes (or injured) don't play.</summary>
	private static List<PlayerGameStats> CreatePlayerLines(Dictionary<Player, int> gameMinutes) =>
		gameMinutes
			.Where(kv => kv.Value > 0)
			.Select(kv => new PlayerGameStats(kv.Key) { Minutes = kv.Value })
			.ToList();

	/// <summary>The five players with the most minutes play each overtime period.</summary>
	private static void AddOvertimeMinutes(List<PlayerGameStats> lines, int overtimes)
	{
		if (overtimes == 0)
			return;
		foreach (var line in lines.OrderByDescending(l => l.Minutes).Take(PlayersOnCourt))
			line.Minutes += overtimes * OvertimeMinutes;
	}

	private static Dictionary<PlayerGameStats, double> RollPlayerNoise(List<PlayerGameStats> lines, Random random) =>
		lines.ToDictionary(l => l, _ => Math.Exp(random.NextGaussian(0, PlayerGameNoiseStdDev)));

	/// <summary>
	/// Splits a team's final score into twos, threes and free throws (always adding up exactly),
	/// works out attempts from shooting percentages, then hands everything out to players.
	/// Also assigns assists and turnovers.
	/// </summary>
	private static void BuildScoringAndPlaymaking(
		List<PlayerGameStats> lines, int points, Dictionary<PlayerGameStats, double> noise, OffensiveStyle style, Random random)
	{
		if (lines.Count == 0)
			return;

		int freeThrowsMade = Math.Clamp(
			(int)Math.Round(random.NextGaussian(FreeThrowsMadeMean + style.FreeThrowsMadeChange, FreeThrowsMadeStdDev)), 4, 40);
		int threesMade = Math.Clamp(
			(int)Math.Round(random.NextGaussian(ThreesMadeMean + style.ThreesMadeChange, ThreesMadeStdDev)), 2, 30);

		// Make sure what's left for two-pointers is non-negative and even.
		while (points - freeThrowsMade - 3 * threesMade < 0)
		{
			if (threesMade > 0) threesMade--;
			else freeThrowsMade--;
		}
		if ((points - freeThrowsMade - 3 * threesMade) % 2 != 0)
			freeThrowsMade += freeThrowsMade > 0 ? -1 : 1;
		int twosMade = (points - freeThrowsMade - 3 * threesMade) / 2;

		int threesAttempted = Attempts(threesMade, ThreePointPctMean, ThreePointPctStdDev, 0.2, 0.55, random);
		int twosAttempted = Attempts(twosMade, TwoPointPctMean, TwoPointPctStdDev, 0.38, 0.68, random);
		int freeThrowsAttempted = Attempts(freeThrowsMade, FreeThrowPctMean, FreeThrowPctStdDev, 0.5, 0.95, random);

		// Morale scales a player's share of everything he produces (not turnovers: an unhappy player
		// doesn't get to hand the ball over less just because he's touching it less).
		double BaseUsage(PlayerGameStats l) =>
			l.Minutes * Math.Exp((l.Player.Overall - 75) / OverallUsageScale) * noise[l] * style.Usage(l.Player);
		double Usage(PlayerGameStats l) => BaseUsage(l) * Morale.StatMultiplier(l.Player);
		double ThreeShare(PlayerGameStats l) =>
			Usage(l) * ThreePointTendency[l.Player.Position] * style.ThreePointUsage(l.Player);
		double TwoShare(PlayerGameStats l) =>
			Usage(l) * TwoPointTendency[l.Player.Position] * style.TwoPointUsage(l.Player);

		Distribute(threesMade, lines, ThreeShare,
			l => { l.ThreePointersMade++; l.ThreePointersAttempted++; }, random, MaxShotShare);
		Distribute(threesAttempted - threesMade, lines, ThreeShare,
			l => l.ThreePointersAttempted++, random, MaxShotShare);

		Distribute(twosMade, lines, TwoShare,
			l => { l.TwoPointersMade++; l.TwoPointersAttempted++; }, random, MaxShotShare);
		Distribute(twosAttempted - twosMade, lines, TwoShare,
			l => l.TwoPointersAttempted++, random, MaxShotShare);

		Distribute(freeThrowsMade, lines, Usage,
			l => { l.FreeThrowsMade++; l.FreeThrowsAttempted++; }, random, MaxFreeThrowShare);
		Distribute(freeThrowsAttempted - freeThrowsMade, lines, Usage,
			l => l.FreeThrowsAttempted++, random, MaxFreeThrowShare);

		int fieldGoalsMade = twosMade + threesMade;
		int assists = Math.Min(fieldGoalsMade,
			(int)Math.Round(fieldGoalsMade * Math.Clamp(
				random.NextGaussian(AssistRateMean + style.AssistRateChange, AssistRateStdDev), 0.4, 0.9)));
		double Playmaking(PlayerGameStats l) =>
			l.Minutes * Math.Exp((l.Player.Overall - 75) / OverallAssistScale) * noise[l]
			* AssistTendency[l.Player.Position] * style.AssistUsage(l.Player) * Morale.StatMultiplier(l.Player);
		Distribute(assists, lines, Playmaking, l => l.Assists++, random, MaxAssistShare);

		int turnovers = Math.Clamp(
			(int)Math.Round(random.NextGaussian(TurnoversMean + style.TurnoversChange, TurnoversStdDev)), 4, 28);
		Distribute(turnovers, lines, BaseUsage, l => l.Turnovers++, random, MaxTurnoverShare);
	}

	/// <summary>Rebounds, steals and blocks for <paramref name="team"/>, based on what <paramref name="opponent"/> did.</summary>
	private static void BuildReboundsAndDefense(
		TeamGameStats team, TeamGameStats opponent, Dictionary<PlayerGameStats, double> noise,
		OffensiveStyle style, DefensiveStyle defenseStyle, Random random)
	{
		var lines = team.Players;
		if (lines.Count == 0)
			return;

		// Happier players crash the boards and play defense harder (see Morale).
		double Floor(PlayerGameStats l) => l.Minutes * noise[l] * Morale.StatMultiplier(l.Player);

		// Offensive rebounds come from the team's own misses.
		double offensiveRate = Math.Clamp(
			random.NextGaussian(OffensiveReboundRateMean + style.OffensiveReboundRateChange, OffensiveReboundRateStdDev), 0.12, 0.4);
		int offensiveRebounds = (int)Math.Round(team.MissedFieldGoals * offensiveRate);
		Distribute(offensiveRebounds, lines, l => Floor(l) * OffensiveReboundTendency[l.Player.Position],
			l => l.OffensiveRebounds++, random);

		// Defensive rebounds come from the opponent's misses they didn't get back themselves.
		// Uses the opponent's offensive rebound rate expectation since theirs may not be assigned yet.
		int opponentMisses = opponent.MissedFieldGoals;
		int opponentOffensive = (int)Math.Round(opponentMisses * OffensiveReboundRateMean);
		int defensiveRebounds = (int)Math.Round((opponentMisses - opponentOffensive) * CreditedDefensiveReboundShare);
		Distribute(defensiveRebounds, lines, l => Floor(l) * DefensiveReboundTendency[l.Player.Position],
			l => l.DefensiveRebounds++, random);

		// Steals can't exceed the opponent's turnovers; blocks can't exceed their missed twos.
		double stealShare = Math.Clamp(
			random.NextGaussian(StealShareOfTurnoversMean + defenseStyle.StealShareChange, StealShareOfTurnoversStdDev), 0.3, 0.85);
		int steals = (int)Math.Round(opponent.Turnovers * stealShare);
		Distribute(steals, lines, l => Floor(l) * StealTendency[l.Player.Position], l => l.Steals++, random);

		int blocks = Math.Clamp(
			(int)Math.Round(random.NextGaussian(BlocksMean + defenseStyle.BlocksChange, BlocksStdDev)), 0, opponent.MissedTwoPointers);
		Distribute(blocks, lines, l => Floor(l) * BlockTendency[l.Player.Position], l => l.Blocks++, random);
	}

	/// <summary>Attempts needed to make <paramref name="made"/> at a randomly rolled percentage.</summary>
	private static int Attempts(int made, double pctMean, double pctStdDev, double minPct, double maxPct, Random random)
	{
		if (made == 0)
			return (int)Math.Round(Math.Max(0, random.NextGaussian(2, 1))); // a few misses even on an 0-fer
		double pct = Math.Clamp(random.NextGaussian(pctMean, pctStdDev), minPct, maxPct);
		return Math.Max(made, (int)Math.Round(made / pct));
	}

	/// <summary>
	/// Hands out <paramref name="count"/> units one at a time, each to a player picked in proportion to their weight.
	/// No player's weight can be more than <paramref name="maxShare"/> of the team's total (the excess is spread
	/// over everyone else in proportion).
	/// </summary>
	private static void Distribute(
		int count,
		IReadOnlyList<PlayerGameStats> lines,
		Func<PlayerGameStats, double> weight,
		Action<PlayerGameStats> award,
		Random random,
		double maxShare = 1.0)
	{
		if (count <= 0 || lines.Count == 0)
			return;

		var weights = lines.Select(weight).ToArray();
		CapShares(weights, maxShare);
		double total = weights.Sum();
		if (total <= 0)
			return;

		for (int unit = 0; unit < count; unit++)
		{
			double roll = random.NextDouble() * total;
			int index = 0;
			while (index < weights.Length - 1 && roll >= weights[index])
			{
				roll -= weights[index];
				index++;
			}
			award(lines[index]);
		}
	}

	/// <summary>
	/// Lowers any weight above <paramref name="maxShare"/> of the total so it's exactly that share, leaving the
	/// others as they are (so they take up the difference in proportion). Capped weights are fixed one by one,
	/// largest first, since capping one changes the total the next is measured against.
	/// </summary>
	private static void CapShares(double[] weights, double maxShare)
	{
		if (maxShare >= 1.0 || weights.Length * maxShare <= 1.0)
			return; // no cap, or too few players for the cap to be possible

		var capped = new bool[weights.Length];
		while (true)
		{
			double freeTotal = 0;
			int cappedCount = 0;
			for (int i = 0; i < weights.Length; i++)
			{
				if (capped[i])
					cappedCount++;
				else
					freeTotal += weights[i];
			}
			// With k players capped at share s, the rest hold (1 - k*s) of the total: total = free / (1 - k*s).
			double total = freeTotal / (1 - cappedCount * maxShare);
			double limit = maxShare * total;

			int largest = -1;
			for (int i = 0; i < weights.Length; i++)
			{
				if (!capped[i] && weights[i] > limit && (largest < 0 || weights[i] > weights[largest]))
					largest = i;
			}
			if (largest < 0)
			{
				for (int i = 0; i < weights.Length; i++)
				{
					if (capped[i])
						weights[i] = limit;
				}
				return;
			}
			capped[largest] = true;
		}
	}
}
