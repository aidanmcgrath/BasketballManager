using System.Collections.Generic;

public class League
{
	public IReadOnlyList<Team> Teams { get; }

	/// <summary>The season currently being played.</summary>
	public Season Season { get; }

	public League(IReadOnlyList<Team> teams, Season season)
	{
		Teams = teams;
		Season = season;
	}
}
