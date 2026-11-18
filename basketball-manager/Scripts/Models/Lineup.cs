using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Helpers for a team's playing-time rotation.</summary>
public static class Lineup
{
	/// <summary>Total player-minutes in a regulation game: 5 players on the floor x 48 minutes.</summary>
	public const int TeamMinutesPerGame = 5 * Player.MaxMinutesPerGame;

	/// <summary>
	/// Default minutes for the best, second-best, ... player at each position.
	/// 32 + 16 = 48 per position, so a full roster adds up to exactly 240.
	/// Anyone deeper on the depth chart starts at 0.
	/// </summary>
	private static readonly int[] DefaultMinutesByDepth = { 32, 16 };

	/// <summary>
	/// When covering for an injured player, teammates are only filled up to this many minutes
	/// (unless there's no other way to cover), so injuries don't create 48-minute workloads.
	/// </summary>
	public const int MaxCoverMinutes = 36;

	/// <summary>
	/// Sets a sensible rotation: the best healthy player at each position starts (around 32 min) and the
	/// next best backs up (around 16 min), with minutes shifted toward the higher-rated starters and backups.
	/// Players injured on <paramref name="gameDate"/> get 0. If a position doesn't have enough healthy
	/// players, its leftover minutes go to the best healthy players elsewhere (up to
	/// <see cref="MaxCoverMinutes"/> each where possible), so the total is still 240.
	/// </summary>
	/// <param name="gameDate">Date of the game the rotation is for, or null to ignore injuries.</param>
	public static void AssignDefaultMinutes(Team team, DateOnly? gameDate = null)
	{
		foreach (var player in team.Roster)
			player.AssignedMinutes = 0;

		var healthy = team.Roster
			.Where(p => gameDate is not { } date || !p.IsInjuredOn(date))
			.OrderByDescending(p => p.Overall)
			.ToList();

		// Depth tiers: tier 0 = the best healthy player at each position (starters), tier 1 = the next best (bench).
		var tiers = DefaultMinutesByDepth.Select(_ => new List<Player>()).ToList();
		int leftover = 0;
		foreach (var position in Enum.GetValues<Position>())
		{
			var depthChart = healthy.Where(p => p.Position == position).ToList();
			for (int depth = 0; depth < DefaultMinutesByDepth.Length; depth++)
			{
				if (depth < depthChart.Count)
					tiers[depth].Add(depthChart[depth]);
				else
					leftover += DefaultMinutesByDepth[depth];
			}
		}

		for (int depth = 0; depth < tiers.Count; depth++)
			AssignTierMinutes(tiers[depth], DefaultMinutesByDepth[depth]);

		leftover = AddAssignedMinutes(leftover, healthy, MaxCoverMinutes);
		AddAssignedMinutes(leftover, healthy, Player.MaxMinutesPerGame);
	}

	/// <summary>Extra (or fewer) minutes per point of OVR above (or below) the average of the player's tier.</summary>
	private const double MinutesPerOverallPoint = 0.5;

	/// <summary>How far a player's minutes can move from their tier's base (e.g. starters 26-38, bench 10-22).</summary>
	private const int MaxTierAdjustment = 6;

	/// <summary>
	/// Splits <paramref name="baseMinutes"/> x tier size among one depth tier (all starters, or all backups),
	/// shifting minutes toward the stronger players: each gets the base, plus
	/// <see cref="MinutesPerOverallPoint"/> per OVR point above the tier average (minus below it).
	/// E.g. starters of 87/87/74/84/78 (avg 82) get about 35/35/28/33/30 instead of 32 each.
	/// The tier's total is unchanged, so the rotation still adds up to 240.
	/// </summary>
	private static void AssignTierMinutes(List<Player> tier, int baseMinutes)
	{
		if (tier.Count == 0)
			return;

		int min = Math.Max(1, baseMinutes - MaxTierAdjustment);
		int max = Math.Min(Player.MaxMinutesPerGame, baseMinutes + MaxTierAdjustment);
		double averageOverall = tier.Average(p => p.Overall);

		var targets = tier.ToDictionary(p => p,
			p => Math.Clamp(baseMinutes + MinutesPerOverallPoint * (p.Overall - averageOverall), min, max));

		// Round down, then hand out the remaining minutes to the largest fractions (higher OVR breaks ties).
		foreach (var player in tier)
			player.AssignedMinutes = (int)Math.Floor(targets[player]);

		int remaining = baseMinutes * tier.Count - tier.Sum(p => p.AssignedMinutes);
		var byFraction = tier
			.OrderByDescending(p => targets[p] - Math.Floor(targets[p]))
			.ThenByDescending(p => p.Overall)
			.ToList();

		// Clamping can leave the total a few minutes off; keep adding to the strongest (or taking from
		// the weakest) players within the limits until it's exact.
		var strongestFirst = tier.OrderByDescending(p => p.Overall).ToList();
		var weakestFirst = Enumerable.Reverse(strongestFirst).ToList();
		bool first = true;
		while (remaining != 0)
		{
			var order = first ? byFraction : remaining > 0 ? strongestFirst : weakestFirst;
			first = false;
			bool changed = false;
			foreach (var player in order)
			{
				if (remaining > 0 && player.AssignedMinutes < max)
				{
					player.AssignedMinutes++;
					remaining--;
					changed = true;
				}
				else if (remaining < 0 && player.AssignedMinutes > min)
				{
					player.AssignedMinutes--;
					remaining++;
					changed = true;
				}
				if (remaining == 0)
					break;
			}
			if (!changed)
				break;
		}
	}

	/// <summary>Hands out <paramref name="needed"/> minutes to players in order, each up to <paramref name="cap"/>. Returns what's left.</summary>
	private static int AddAssignedMinutes(int needed, IEnumerable<Player> candidates, int cap)
	{
		foreach (var player in candidates)
		{
			if (needed == 0)
				break;
			int added = Math.Min(Math.Max(0, cap - player.AssignedMinutes), needed);
			player.AssignedMinutes += added;
			needed -= added;
		}
		return needed;
	}

	/// <summary>
	/// Players who are injured on <paramref name="gameDate"/> but still have minutes assigned.
	/// The user's team can't play a game until this is empty.
	/// </summary>
	public static List<Player> InjuredWithMinutes(Team team, DateOnly gameDate) =>
		team.Roster.Where(p => p.AssignedMinutes > 0 && p.IsInjuredOn(gameDate)).ToList();

	/// <summary>
	/// Minutes each player will actually play in a game on <paramref name="date"/>.
	/// Healthy players get their assigned minutes. An injured player's minutes go to healthy
	/// teammates: first at the same position, then anyone, best overall first, each filled up to
	/// <see cref="MaxCoverMinutes"/> (or up to 48 only if nothing else can cover).
	/// Assigned minutes themselves are never changed, so the rotation returns once players heal.
	/// </summary>
	public static Dictionary<Player, int> GetGameMinutes(Team team, DateOnly date)
	{
		var minutes = team.Roster.ToDictionary(p => p, p => p.IsInjuredOn(date) ? 0 : p.AssignedMinutes);
		var healthy = team.Roster.Where(p => !p.IsInjuredOn(date)).OrderByDescending(p => p.Overall).ToList();

		int Fill(int needed, IEnumerable<Player> candidates, int cap)
		{
			foreach (var player in candidates)
			{
				if (needed == 0)
					break;
				int room = cap - minutes[player];
				if (room <= 0)
					continue;
				int added = Math.Min(room, needed);
				minutes[player] += added;
				needed -= added;
			}
			return needed;
		}

		var injured = team.Roster
			.Where(p => p.IsInjuredOn(date) && p.AssignedMinutes > 0)
			.OrderByDescending(p => p.AssignedMinutes);
		foreach (var player in injured)
		{
			int needed = player.AssignedMinutes;
			needed = Fill(needed, healthy.Where(p => p.Position == player.Position), MaxCoverMinutes);
			needed = Fill(needed, healthy, MaxCoverMinutes);
			Fill(needed, healthy, Player.MaxMinutesPerGame);
		}

		return minutes;
	}

	/// <summary>
	/// Orders players for display as a rotation:
	///   1. The player with the most minutes at PG, SG, SF, PF, C (in that order)
	///   2. The player with the 2nd most minutes at PG, SG, SF, PF, C
	///   3. Everyone else, most minutes first
	/// Ties on minutes go to the higher overall.
	/// </summary>
	public static List<Player> OrderByRotation(IEnumerable<Player> players)
	{
		var byMinutes = players
			.OrderByDescending(p => p.AssignedMinutes)
			.ThenByDescending(p => p.Overall)
			.ToList();

		var ordered = new List<Player>(byMinutes.Count);
		for (int depth = 0; depth < 2; depth++)
		{
			foreach (var position in Enum.GetValues<Position>())
			{
				var next = byMinutes.FirstOrDefault(p => p.Position == position && !ordered.Contains(p));
				if (next is not null)
					ordered.Add(next);
			}
		}

		ordered.AddRange(byMinutes.Where(p => !ordered.Contains(p)));
		return ordered;
	}
}
