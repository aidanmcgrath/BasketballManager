using System.Collections.Generic;

public class League
{
	public IReadOnlyList<Team> Teams { get; }

	/// <summary>The season currently being played.</summary>
	public Season Season { get; }

	/// <summary>Players without a team (e.g. whose contracts expired and weren't re-signed).</summary>
	public List<Player> FreeAgents { get; } = new();

	public League(IReadOnlyList<Team> teams, Season season)
	{
		Teams = teams;
		Season = season;
	}
}
