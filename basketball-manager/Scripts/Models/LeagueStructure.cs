using System;
using System.Collections.Generic;

public enum Conference
{
	Eastern,
	Western,
}

public enum Division
{
	Atlantic,
	Central,
	Southeast,
	Northwest,
	Pacific,
	Southwest,
}

/// <summary>How divisions map onto conferences.</summary>
public static class LeagueStructure
{
	public static Conference ConferenceOf(Division division) => division switch
	{
		Division.Atlantic or Division.Central or Division.Southeast => Conference.Eastern,
		Division.Northwest or Division.Pacific or Division.Southwest => Conference.Western,
		_ => throw new ArgumentOutOfRangeException(nameof(division), division, null),
	};

	public static IEnumerable<Division> DivisionsIn(Conference conference)
	{
		foreach (var division in Enum.GetValues<Division>())
		{
			if (ConferenceOf(division) == conference)
				yield return division;
		}
	}
}
