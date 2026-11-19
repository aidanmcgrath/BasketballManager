using System.Collections.Generic;

public class League
{
	public IReadOnlyList<Team> Teams { get; }

	/// <summary>The season currently being played (replaced when a new season starts).</summary>
	public Season Season { get; set; }

	/// <summary>Players without a team (e.g. whose contracts expired and weren't re-signed).</summary>
	public List<Player> FreeAgents { get; } = new();

	public League(IReadOnlyList<Team> teams, Season season)
	{
		Teams = teams;
		Season = season;
	}
}
