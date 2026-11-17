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
