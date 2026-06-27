using WispinValley.Views;

namespace WispinValley;

public partial class AppShell : Shell
{
	public AppShell(MainMenuPage mainMenuPage)
	{
		InitializeComponent();
		Items.Clear();
		Items.Add(new ShellContent
		{
			Title = "Wispin Valley",
			Content = mainMenuPage,
			Route = "MainMenu"
		});

		Routing.RegisterRoute(nameof(GamePage), typeof(GamePage));
		Routing.RegisterRoute(nameof(RulesPage), typeof(RulesPage));
	}
}
