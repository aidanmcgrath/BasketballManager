using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// What changed with the user team's health over a stretch of simulation:
/// who got hurt, and who is healthy again for the next game.
/// </summary>
public class InjuryReport
{
	/// <summary>Injuries suffered by the team's players during the simulated games, oldest first.</summary>
	public List<Injury> NewInjuries { get; } = new();

	/// <summary>Players who were injured before the simulation and are now healthy for the next game.</summary>
	public List<Player> Recovered { get; } = new();

	/// <summary>Date of the team's next game (or the current date if their season is over).</summary>
	public DateOnly NextGameDate { get; set; }

	public bool IsEmpty => NewInjuries.Count == 0 && Recovered.Count == 0;

	/// <summary>Players unavailable on <paramref name="date"/>.</summary>
	public static HashSet<Player> InjuredOn(Team team, DateOnly date) =>
		team.Roster.Where(p => p.IsInjuredOn(date)).ToHashSet();
}
