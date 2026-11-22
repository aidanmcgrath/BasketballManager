using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Trades between the user's team and AI teams, during the regular season.
///
/// Value: every player and draft pick has a trade value. A player's is mostly his overall, on a steep
/// curve (one star is worth far more than several role players), scaled by age (young players have upside,
/// players past 30 are worth less each year) and cut for a long injury. A pick's value is what the player
/// taken there is likely to be worth: high for an early first-rounder, small for a second-rounder. This
/// year's picks are judged by where the original team is likely to finish (its strength early in the
/// season, its record more and more as the season goes on); next year's are closer to a mid-round guess.
///
/// Trading away: AI teams make offers worth a little less than the player (they want to win the trade).
/// Trading for: the team may refuse outright (more likely the better the player is, and more again for its
/// best player); otherwise it names packages from the user's team worth a bit more than him.
///
/// Packages are at most three assets, and every trade keeps both rosters between 13 and 15 players (or
/// at least no further outside that range than they already are) and passes the salary-matching rules
/// for both teams (see <see cref="SalaryCap.TradeWorks"/>). Trading closes at the deadline in early February.
/// </summary>
public static class TradeManager
{
	/// <summary>Draft picks can be traded for the next this-many drafts.</summary>
	public const int TradableDraftYears = 2;

	// Trading away: what AI teams offer, as a share of the player's value.
	private const double OfferMin = 0.82, OfferGoal = 0.93, OfferMax = 1.03;
	private const double OfferInterestChance = 0.6;
	public const int MaxOffers = 6;

	// Trading for: what the team asks for, as a share of the player's value.
	private const double AskMin = 1.08, AskGoal = 1.17, AskMax = 1.4;
	private const int MaxAskOptions = 3;

	// Refusing to trade a player: the chance starts above this value and climbs to the cap.
	private const double RefuseAboveValue = 70;
	private const double RefuseValueRange = 150;
	private const double MaxRefuseChance = 0.92;
	private const double BestPlayerRefuseBonus = 0.15;

	/// <summary>
	/// The trade deadline, as in the modern NBA: the first Thursday on or after February 3 (e.g. Feb 6, 2025;
	/// Feb 5, 2026). Trades are allowed through the end of that day.
	/// </summary>
	public static DateOnly TradeDeadline(Season season)
	{
		var date = new DateOnly(season.StartYear + 1, 2, 3);
		while (date.DayOfWeek != DayOfWeek.Thursday)
			date = date.AddDays(1);
		return date;
	}

	/// <summary>Trades can be made during the regular season, up to the trade deadline.</summary>
	public static bool IsTradingOpen(League league) =>
		league.Season.Offseason is null && !league.Season.IsRegularSeasonComplete
		&& league.Season.CurrentDate <= TradeDeadline(league.Season);

	/// <summary>Days left until the deadline (0 on deadline day), or null once it has passed.</summary>
	public static int? DaysUntilDeadline(League league)
	{
		int days = TradeDeadline(league.Season).DayNumber - league.Season.CurrentDate.DayNumber;
		return days >= 0 && IsTradingOpen(league) ? days : null;
	}

	// ---------------------------------------------------------------------
	// Value
	// ---------------------------------------------------------------------

	/// <summary>A player's trade value: overall on a steep curve, scaled by age and any long injury.</summary>
	public static double PlayerValue(Player player, DateOnly today)
	{
		double overall = player.Overall;
		double value = overall <= 60 ? 0.5 : Math.Max(0.5, 10 * Math.Pow((overall - 60) / 10.0, 3));
		value *= AgeFactor(player.Age);

		if (player.Injury is { } injury && injury.ReturnDate > today)
		{
			int daysOut = injury.ReturnDate.DayNumber - today.DayNumber;
			value *= daysOut > 60 ? 0.7 : daysOut > 21 ? 0.85 : 1.0;
		}
		return value;
	}

	private static double AgeFactor(int age) => age switch
	{
		<= 21 => 1.35,
		22 => 1.3,
		23 => 1.25,
		24 => 1.18,
		25 => 1.1,
		26 => 1.05,
		<= 29 => 1.0,
		30 => 0.9,
		31 => 0.8,
		32 => 0.7,
		33 => 0.6,
		34 => 0.5,
		_ => 0.4,
	};

	/// <summary>
	/// Everything that depends on the league's current state (projected draft order, today's date),
	/// worked out once for a round of trade talks.
	/// </summary>
	public sealed class Context
	{
		public League League { get; }
		public DateOnly Today { get; }
		private readonly Dictionary<Team, double> _projectedSlot = new();
		private readonly Dictionary<Team, int> _strengthRank = new();

		/// <summary>The next draft (this season's).</summary>
		public int FirstDraftYear => League.Season.StartYear + 1;

		public Context(League league)
		{
			League = league;
			Today = league.Season.CurrentDate;
			var season = league.Season;

			// 1 = worst. Strength: team overall. Record: win %, then point differential.
			var byStrength = league.Teams.OrderBy(t => t.Overall).ToList();
			var byRecord = league.Teams
				.OrderBy(t => season.RecordFor(t).WinPct)
				.ThenBy(t => season.RecordFor(t).PointDifferentialPerGame)
				.ToList();
			foreach (var team in league.Teams)
			{
				int strength = byStrength.IndexOf(team) + 1;
				int record = byRecord.IndexOf(team) + 1;
				double progress = Math.Clamp(season.RecordFor(team).GamesPlayed / 82.0, 0, 1);
				double slot = (1 - progress) * strength + progress * record;
				// Still some doubt about where they'll end up.
				_projectedSlot[team] = Math.Clamp(15.5 + (slot - 15.5) * 0.85, 1, 30);
				_strengthRank[team] = strength;
			}
		}

		public double Value(Player player) => PlayerValue(player, Today);

		/// <summary>Where the pick is expected to land in its round (1-30), or null for a later draft (too far off to say).</summary>
		public double? ProjectedSlot(FuturePick pick) =>
			pick.Year == FirstDraftYear ? _projectedSlot[pick.OriginalTeam] : null;

		public double Value(FuturePick pick)
		{
			double slot = ProjectedSlot(pick) ?? 15.5 + (_strengthRank[pick.OriginalTeam] - 15.5) * 0.5;
			double t = (30 - slot) / 29.0;
			double value = pick.Round == 1 ? 8 + 72 * t * t : 1.5 + 2.5 * t;
			return pick.Year == FirstDraftYear ? value : value * 0.9;
		}

		/// <summary>e.g. "2027 1st round (BOS) · proj. #8", or "2028 1st round (BOS)".</summary>
		public string Describe(FuturePick pick)
		{
			string text = $"{pick.Name} ({pick.OriginalTeam.Abbreviation})";
			if (ProjectedSlot(pick) is { } slot)
				text += $"  ·  proj. #{(int)Math.Round(slot) + (pick.Round - 1) * 30}";
			return text;
		}

		/// <summary>The picks <paramref name="team"/> owns in the next <see cref="TradableDraftYears"/> drafts.</summary>
		public List<FuturePick> PicksOwnedBy(Team team)
		{
			var picks = new List<FuturePick>();
			for (int year = FirstDraftYear; year < FirstDraftYear + TradableDraftYears; year++)
			{
				foreach (var original in League.Teams)
				{
					for (int round = 1; round <= Draft.Rounds; round++)
					{
						var pick = new FuturePick(year, round, original);
						if (League.PickOwner(pick) == team)
							picks.Add(pick);
					}
				}
			}
			return picks.OrderBy(p => p.Year).ThenBy(p => p.Round).ThenBy(p => p.OriginalTeam != team).ToList();
		}
	}

	// ---------------------------------------------------------------------
	// Offers and asks
	// ---------------------------------------------------------------------

	// Offers and answers are kept for the rest of the day, so looking again doesn't change them.
	private static DateOnly _cacheDate;
	private static League? _cacheLeague;
	private static readonly Dictionary<Player, List<TradeOffer>> CachedOffers = new();
	private static readonly Dictionary<Player, TradeResponse> CachedResponses = new();

	/// <summary>Forgets cached offers (after anything that changes a roster).</summary>
	public static void ClearCache()
	{
		CachedOffers.Clear();
		CachedResponses.Clear();
	}

	private static void CheckCache(League league)
	{
		if (_cacheLeague != league || _cacheDate != league.Season.CurrentDate)
		{
			ClearCache();
			_cacheLeague = league;
			_cacheDate = league.Season.CurrentDate;
		}
	}

	/// <summary>
	/// Offers from AI teams for one of the user's players (best first). Each interested team offers a
	/// package worth a little less than him.
	/// </summary>
	public static List<TradeOffer> OffersFor(League league, Team userTeam, Player player, Random random)
	{
		CheckCache(league);
		if (CachedOffers.TryGetValue(player, out var cached))
			return cached;

		var context = new Context(league);
		double value = context.Value(player);
		var giving = TradePackage.Of(player, value);

		var offers = new List<TradeOffer>();
		foreach (var team in league.Teams.Where(t => t != userTeam).OrderBy(_ => random.Next()))
		{
			if (random.NextDouble() >= OfferInterestChance)
				continue;

			// User sends the player and gets the package: both rosters must stay in range, and both teams
			// must pass the salary-matching rules.
			var sending = new[] { player };
			bool Works(IReadOnlyCollection<Player> players) =>
				RosterStaysInRange(userTeam, 1, players.Count) && RosterStaysInRange(team, players.Count, 1)
				&& SalaryCap.TradeWorks(userTeam, sending, players) && SalaryCap.TradeWorks(team, players, sending);
			var package = FindPackages(context, team, value * OfferMin, value * OfferMax, value * OfferGoal, Works, 1, random)
				.FirstOrDefault();
			if (package is not null)
				offers.Add(new TradeOffer(team, giving, package));
		}

		var result = offers.OrderByDescending(o => o.UserGets.Value).Take(MaxOffers).ToList();
		CachedOffers[player] = result;
		return result;
	}

	/// <summary>
	/// The owning team's answer when the user asks about <paramref name="target"/>: a refusal, or up to three
	/// packages from the user's team they'd take for him.
	/// </summary>
	public static TradeResponse AskAbout(League league, Team userTeam, Player target, Random random)
	{
		CheckCache(league);
		if (CachedResponses.TryGetValue(target, out var cached))
			return cached;

		var context = new Context(league);
		var team = league.Teams.First(t => t.Roster.Contains(target));
		double value = context.Value(target);
		string name = target.FullName;

		bool isBest = team.Roster.All(p => p == target || context.Value(p) <= value);
		// Even the biggest stars are occasionally available.
		double refuseChance = Math.Min(MaxRefuseChance,
			Math.Max(0, (value - RefuseAboveValue) / RefuseValueRange)
			+ (isBest && value > RefuseAboveValue ? BestPlayerRefuseBonus : 0));

		TradeResponse response;
		if (random.NextDouble() < refuseChance)
		{
			response = new TradeResponse { Refused = true, Message = Pick(random,
				$"{name} isn't available. He's the centerpiece of what we're building.",
				$"Not happening, Coach. We're not trading {name}.",
				$"We've had calls on {name} all season. The answer's still no.",
				$"You can ask, but {name} isn't going anywhere.") };
		}
		else
		{
			// Cheap players still cost something: at least a few points of value.
			double min = Math.Max(value * AskMin, value + 1);
			double max = Math.Max(value * AskMax, value + 4);
			double goal = Math.Max(value * AskGoal, value + 2);
			var receiving = TradePackage.Of(target, value);

			// User gets the player and sends the package (rosters and salary matching checked for both teams).
			var getting = new[] { target };
			bool Works(IReadOnlyCollection<Player> players) =>
				RosterStaysInRange(userTeam, players.Count, 1) && RosterStaysInRange(team, 1, players.Count)
				&& SalaryCap.TradeWorks(userTeam, players, getting) && SalaryCap.TradeWorks(team, getting, players);
			var options = FindPackages(context, userTeam, min, max, goal, Works, MaxAskOptions, random)
				.Select(p => new TradeOffer(team, p, receiving))
				.ToList();

			response = options.Count == 0
				? new TradeResponse { Message = $"We'd listen on {name}, but nothing on your roster gets it done for us under the salary-matching rules." }
				: new TradeResponse
				{
					Options = options,
					Message = Pick(random,
						$"We'd move {name}, but it'll cost you. Any of these would get it done:",
						$"For {name}? We'd need a real return. Here's what we'd take:",
						$"{name} is available for the right price. Pick one:"),
				};
		}

		CachedResponses[target] = response;
		return response;
	}

	private static string Pick(Random random, params string[] lines) => lines[random.Next(lines.Length)];

	/// <summary>
	/// True if a team that sends <paramref name="playersOut"/> players and receives <paramref name="playersIn"/>
	/// ends up with 13-15 players (or, if it's already outside that range, no further outside it).
	/// </summary>
	private static bool RosterStaysInRange(Team team, int playersOut, int playersIn)
	{
		int now = team.Roster.Count;
		int after = now - playersOut + playersIn;
		return after <= Math.Max(FreeAgencyManager.MaxRosterSize, now)
			&& after >= Math.Min(RosterMoves.MinRosterSize, now);
	}

	private sealed record Asset(Player? Player, FuturePick? Pick, double Value);

	/// <summary>
	/// Packages of up to three of <paramref name="team"/>'s players and picks worth between <paramref name="min"/>
	/// and <paramref name="max"/>, closest to <paramref name="goal"/> first (fewer pieces preferred, with a
	/// little randomness). Each has a different main piece. <paramref name="playersWork"/> checks the players in
	/// a package against the roster limits and salary-matching rules.
	/// </summary>
	private static List<TradePackage> FindPackages(Context context, Team team, double min, double max, double goal,
		Func<IReadOnlyCollection<Player>, bool> playersWork, int count, Random random)
	{
		var assets = team.Roster.Select(p => new Asset(p, null, context.Value(p)))
			.Concat(context.PicksOwnedBy(team).Select(p => new Asset(null, p, context.Value(p))))
			.Where(a => a.Value <= max)
			.OrderByDescending(a => a.Value)
			.ToList();

		var candidates = new List<(List<Asset> Assets, double Value, double Score)>();
		void Consider(List<Asset> combo)
		{
			double value = combo.Sum(a => a.Value);
			if (value < min || value > max)
				return;
			if (!playersWork(combo.Where(a => a.Player is not null).Select(a => a.Player!).ToList()))
				return;
			double score = Math.Abs(value - goal) / goal + 0.05 * (combo.Count - 1) + random.NextDouble() * 0.08;
			candidates.Add((combo, value, score));
		}

		for (int i = 0; i < assets.Count; i++)
		{
			Consider(new List<Asset> { assets[i] });
			for (int j = i + 1; j < assets.Count; j++)
			{
				if (assets[i].Value + assets[j].Value > max)
					continue;
				Consider(new List<Asset> { assets[i], assets[j] });
				for (int k = j + 1; k < assets.Count; k++)
					Consider(new List<Asset> { assets[i], assets[j], assets[k] });
			}
		}

		var packages = new List<TradePackage>();
		var usedMainPieces = new HashSet<Asset>();
		foreach (var candidate in candidates.OrderBy(c => c.Score))
		{
			var main = candidate.Assets[0]; // highest value (assets are sorted)
			if (!usedMainPieces.Add(main))
				continue;
			packages.Add(new TradePackage(
				candidate.Assets.Where(a => a.Player is not null).Select(a => a.Player!),
				candidate.Assets.Where(a => a.Pick is not null).Select(a => a.Pick!.Value),
				candidate.Value));
			if (packages.Count >= count)
				break;
		}
		return packages;
	}

	// ---------------------------------------------------------------------
	// Making the trade
	// ---------------------------------------------------------------------

	/// <summary>True if every player and pick in the offer is still where the offer expects.</summary>
	public static bool IsStillValid(League league, Team userTeam, TradeOffer offer) =>
		offer.UserGives.Players.All(userTeam.Roster.Contains)
		&& offer.UserGets.Players.All(offer.Partner.Roster.Contains)
		&& offer.UserGives.Picks.All(p => league.PickOwner(p) == userTeam)
		&& offer.UserGets.Picks.All(p => league.PickOwner(p) == offer.Partner);

	/// <summary>
	/// Swaps the players and picks. Players who change teams start with no minutes, so both rotations are
	/// redone with Auto-assign (and the AI team re-picks its strategies).
	/// </summary>
	public static void Execute(League league, Team userTeam, TradeOffer offer)
	{
		if (!IsStillValid(league, userTeam, offer))
			throw new InvalidOperationException("This trade is no longer possible.");

		var partner = offer.Partner;
		Move(league, offer.UserGives, userTeam, partner);
		Move(league, offer.UserGets, partner, userTeam);

		var season = league.Season;
		foreach (var team in new[] { userTeam, partner })
		{
			var date = season.UpcomingGameFor(team)?.Date ?? season.CurrentDate;
			Lineup.AssignDefaultMinutes(team, date);
		}
		var partnerDate = season.UpcomingGameFor(partner)?.Date ?? season.CurrentDate;
		partner.OffensiveStrategy = OffensiveStrategies.BestFit(partner, partnerDate);
		partner.DefensiveStrategy = DefensiveStrategies.BestFit(partner, partnerDate);

		ClearCache();
	}

	private static void Move(League league, TradePackage package, Team from, Team to)
	{
		foreach (var player in package.Players)
		{
			from.Roster.Remove(player);
			player.AssignedMinutes = 0;
			to.Roster.Add(player);
		}
		foreach (var pick in package.Picks)
			league.SetPickOwner(pick, to);
	}
}
