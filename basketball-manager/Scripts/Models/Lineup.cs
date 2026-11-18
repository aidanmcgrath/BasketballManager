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

	/// <summary>Sets a sensible starting rotation: at each position, the best players get the most minutes.</summary>
	public static void AssignDefaultMinutes(Team team)
	{
		foreach (var positionGroup in team.Roster.GroupBy(p => p.Position))
		{
			var depthChart = positionGroup.OrderByDescending(p => p.Overall).ToList();
			for (int depth = 0; depth < depthChart.Count; depth++)
			{
				depthChart[depth].AssignedMinutes = depth < DefaultMinutesByDepth.Length
					? DefaultMinutesByDepth[depth]
					: 0;
			}
		}
	}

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
