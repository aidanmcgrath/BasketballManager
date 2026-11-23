using System.Linq;
using Godot;

/// <summary>
/// The team's salary cap picture: payroll against the cap, tax line and aprons, what that allows (cap space,
/// Mid-Level Exception, trade matching), the luxury tax bill, and any dead money.
/// </summary>
public static class SalaryCapPopup
{
	private const int PopupWidth = 560;

	/// <summary>A "Salary Cap" button for screen headers that opens this popup.</summary>
	public static Button CreateButton(Node parent, Team team)
	{
		var button = new Button
		{
			Text = "Salary Cap",
			CustomMinimumSize = new Vector2(130, 38),
			SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
		};
		button.AddThemeFontSizeOverride("font_size", 16);
		button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
		button.Pressed += () => Show(parent, team);
		return button;
	}

	public static PopupPanel Show(Node parent, Team team)
	{
		var popup = new PopupPanel { Exclusive = true };
		popup.AddThemeStyleboxOverride("panel",
			UiTheme.CreateBox(UiTheme.PopupBackground, cornerRadius: 8, paddingHorizontal: 24, paddingVertical: 20, border: UiTheme.Border));
		var content = new VBoxContainer { CustomMinimumSize = new Vector2(PopupWidth, 0) };
		content.AddThemeConstantOverride("separation", 8);
		popup.AddChild(content);

		decimal payroll = SalaryCap.Payroll(team);
		content.AddChild(UiTheme.CreateLabel($"Salary Cap  ·  {team.FullName}", 22, UiTheme.Accent));
		content.AddChild(UiTheme.CreateLabel($"Payroll: {ContractNegotiation.Money(payroll)}  ·  {SalaryCap.Status(team)}", 18, StatusColor(payroll)));
		content.AddChild(new HSeparator());

		// The thresholds, with the one the team has passed highlighted.
		foreach (var (name, amount, meaning) in new[]
		{
			("Salary floor", SalaryCap.Floor, "Minimum team payroll"),
			("Salary cap", SalaryCap.Cap, "Above it, free agents need an exception"),
			("Luxury tax", SalaryCap.TaxLine, "Payroll above it is taxed"),
			("First apron", SalaryCap.FirstApron, "Smaller MLE; trades take back ≤ 110%"),
			("Second apron", SalaryCap.SecondApron, "No MLE; trades can't add salary"),
		})
		{
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 10);
			bool passed = payroll > amount;
			var label = UiTheme.CreateLabel(name, 16, passed ? UiTheme.Text : UiTheme.MutedText);
			label.CustomMinimumSize = new Vector2(130, 0);
			row.AddChild(label);
			var value = UiTheme.CreateLabel(ContractNegotiation.Money(amount), 16, passed ? UiTheme.Text : UiTheme.MutedText);
			value.CustomMinimumSize = new Vector2(90, 0);
			row.AddChild(value);
			row.AddChild(UiTheme.CreateLabel(meaning, 14, UiTheme.MutedText));
			content.AddChild(row);
		}
		content.AddChild(new HSeparator());

		// What the team can do.
		decimal space = SalaryCap.CapSpace(team);
		decimal mle = SalaryCap.MidLevelRemaining(team);
		string mleName = payroll <= SalaryCap.FirstApron ? "non-taxpayer" : "taxpayer";
		content.AddChild(Line(space > 0
			? $"Cap space: {ContractNegotiation.Money(space)} to sign free agents outright."
			: "No cap space: free agents can only be signed with an exception."));
		content.AddChild(Line(mle > 0
			? $"Mid-Level Exception ({mleName}): {ContractNegotiation.Money(mle)} left this season."
			: payroll > SalaryCap.SecondApron
				? "No Mid-Level Exception above the second apron."
				: "Mid-Level Exception: used up for this season."));
		content.AddChild(Line("Minimum contracts can always be offered. Your own players can always be re-signed (Bird rights)."));

		decimal tax = SalaryCap.LuxuryTax(payroll);
		content.AddChild(Line(tax > 0
			? $"Luxury tax bill at this payroll: {ContractNegotiation.Money(tax)}"
			: $"Luxury tax: none ({ContractNegotiation.Money(SalaryCap.TaxLine - payroll)} below the tax line)."));
		if (payroll < SalaryCap.Floor)
			content.AddChild(Line($"Below the salary floor by {ContractNegotiation.Money(SalaryCap.Floor - payroll)}. (In the NBA the " +
				"shortfall is paid to the team's players at season's end; there's no penalty here.)"));

		var dead = team.DeadMoney.Where(d => d.YearsRemaining > 0).ToList();
		if (dead.Count > 0)
		{
			content.AddChild(new HSeparator());
			content.AddChild(UiTheme.CreateLabel($"Dead money: {ContractNegotiation.Money(SalaryCap.DeadMoney(team))}", 16, UiTheme.Injury));
			foreach (var d in dead)
				content.AddChild(Line($"{d.PlayerName}: {ContractNegotiation.Money(d.Salary)} per year, {(d.YearsRemaining == 1 ? "1 more season" : $"{d.YearsRemaining} more seasons")}"));
		}

		var close = new Button { Text = "Close", CustomMinimumSize = new Vector2(120, 40), SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd };
		close.Pressed += popup.Hide;
		content.AddChild(close);

		parent.AddChild(popup);
		popup.PopupHide += popup.QueueFree;
		UiTheme.ShowFitted(popup);
		return popup;

		Label Line(string text) => UiTheme.CreateWrappedLabel(text, PopupWidth, 15);
	}

	/// <summary>Muted under the cap, accent over it, red past the tax.</summary>
	public static Color StatusColor(decimal payroll) =>
		payroll > SalaryCap.TaxLine ? UiTheme.Injury : payroll > SalaryCap.Cap ? UiTheme.Accent : UiTheme.Text;
}
