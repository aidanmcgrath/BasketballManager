using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The right to a future draft pick: the <paramref name="Round"/> pick in the <paramref name="Year"/> draft that
/// <paramref name="OriginalTeam"/> would make. It belongs to the original team unless it has been traded
/// (see <see cref="League.PickOwner"/>); its position in the draft still comes from the original team's record.
/// </summary>
public readonly record struct FuturePick(int Year, int Round, Team OriginalTeam)
{
	/// <summary>e.g. "2027 1st round".</summary>
	public string Name => $"{Year} {(Round == 1 ? "1st" : "2nd")} round";
}

/// <summary>One side of a trade: the players and draft picks a team sends.</summary>
public class TradePackage
{
	public List<Player> Players { get; } = new();
	public List<FuturePick> Picks { get; } = new();

	/// <summary>Total trade value, as the trading team sees it.</summary>
	public double Value { get; set; }

	public bool IsEmpty => Players.Count == 0 && Picks.Count == 0;
	public int AssetCount => Players.Count + Picks.Count;

	public TradePackage() { }

	public TradePackage(IEnumerable<Player> players, IEnumerable<FuturePick> picks, double value)
	{
		Players.AddRange(players);
		Picks.AddRange(picks);
		Value = value;
	}

	public static TradePackage Of(Player player, double value) => new(new[] { player }, Enumerable.Empty<FuturePick>(), value);
}

/// <summary>A trade between the user's team and <see cref="Partner"/>.</summary>
public class TradeOffer
{
	public Team Partner { get; }

	/// <summary>What the user's team sends.</summary>
	public TradePackage UserGives { get; }

	/// <summary>What the user's team receives.</summary>
	public TradePackage UserGets { get; }

	public TradeOffer(Team partner, TradePackage userGives, TradePackage userGets)
	{
		Partner = partner;
		UserGives = userGives;
		UserGets = userGets;
	}
}

/// <summary>A team's answer when the user asks about one of its players.</summary>
public class TradeResponse
{
	/// <summary>The player isn't available at any price.</summary>
	public bool Refused { get; init; }

	/// <summary>What the team says (shown above any options).</summary>
	public string Message { get; init; } = "";

	/// <summary>Packages from the user's team they'd accept (empty if refused or the user can't afford him).</summary>
	public List<TradeOffer> Options { get; init; } = new();
}
