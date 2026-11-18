/// <summary>The user: the team's head coach.</summary>
public class Coach
{
	public const int MaxNameLength = 20;

	public string FirstName { get; }
	public string LastName { get; }

	public Coach(string firstName, string lastName)
	{
		FirstName = firstName;
		LastName = lastName;
	}

	/// <summary>True once the assistant coach has explained the playoffs (shown the first time the team qualifies).</summary>
	public bool HasSeenPlayoffIntro { get; set; }

	/// <summary>e.g. "Alex Smith" (for records, save files, etc.).</summary>
	public string FullName => $"{FirstName} {LastName}";

	/// <summary>How people address the user directly, e.g. "Coach Smith".</summary>
	public string AddressedAs => $"Coach {LastName}";
}
