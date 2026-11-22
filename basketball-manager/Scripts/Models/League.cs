using System.Collections.Generic;
using System.Linq;

public class League
{
	public IReadOnlyList<Team> Teams { get; }

	/// <summary>The season currently being played (replaced when a new season starts).</summary>
	public Season Season { get; set; }

	/// <summary>Players without a team (e.g. whose contracts expired and weren't re-signed).</summary>
	public List<Player> FreeAgents { get; } = new();

	/// <summary>Future draft picks that have been traded, and who owns them now. Untraded picks aren't listed.</summary>
	public Dictionary<FuturePick, Team> TradedPicks { get; } = new();

	public League(IReadOnlyList<Team> teams, Season season)
	{
		Teams = teams;
		Season = season;
	}

	/// <summary>Who owns <paramref name="pick"/> now (its original team unless it was traded).</summary>
	public Team PickOwner(FuturePick pick) => TradedPicks.GetValueOrDefault(pick) ?? pick.OriginalTeam;

	/// <summary>Gives <paramref name="pick"/> to <paramref name="owner"/>.</summary>
	public void SetPickOwner(FuturePick pick, Team owner)
	{
		if (owner == pick.OriginalTeam)
			TradedPicks.Remove(pick);
		else
			TradedPicks[pick] = owner;
	}

	/// <summary>Forgets traded picks for drafts up to and including <paramref name="year"/> (they've been used).</summary>
	public void ClearTradedPicksThrough(int year)
	{
		foreach (var pick in TradedPicks.Keys.Where(p => p.Year <= year).ToList())
			TradedPicks.Remove(pick);
	}
}
