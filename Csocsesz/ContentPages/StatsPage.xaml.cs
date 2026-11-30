using Csocsesz.Classes;

namespace Csocsesz.ContentPages;

public partial class StatsPage : ContentPage
{
    private int punishments = 0;
    private Mode mode = AppSettings.mode;
    private bool board = false;                 // leaderboard instead of one player/team
    private string sortKey = "Win %";
    // Placeholders in the pickers; a real player always has a non-empty id.
    private static readonly Player Anyone = new() { id = "", name = "Anyone" };
    private static readonly Player NoMate = new() { id = "", name = "—" };
	public StatsPage()
	{
		InitializeComponent();
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        await Task.Yield();

        try
        {
            await Start();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Error", ex.Message, "OK");
        }
    }
    private async Task Start()
    {
        PlayerPicker.ItemsSource = DataStore.Players;
        PlayerPicker.SelectedIndex = DataStore.Players.IndexOf(AppSettings.playerRed);
        Player2Picker.ItemsSource = new[] { NoMate }.Concat(DataStore.Players).ToList();
        Player2Picker.SelectedItem = (object?)AppSettings.playerRed2 ?? NoMate;
        OppPicker.ItemsSource = new[] { Anyone }.Concat(DataStore.Players).ToList();
        OppPicker.SelectedItem = Anyone;
        Opp2Picker.ItemsSource = new[] { NoMate }.Concat(DataStore.Players).ToList();
        Opp2Picker.SelectedItem = NoMate;
        UpdateLabels();

        Navbar.setButtonColor();
    }
    private void ModeButtonClicked(object sender, EventArgs e)
    {
        mode = sender == Mode2v2Button ? Mode.TwoVsTwo : Mode.OneVsOne;
        punishments = 0;
        UpdateLabels();
    }
    private void BoardButtonClicked(object sender, EventArgs e)
    {
        board = !board;
        UpdateLabels();
    }
    void OnPlayerChanged(object sender, EventArgs e)
    {
        UpdateLabels();
    }
    private async void PunishmentPlusButtonClicked(object sender, EventArgs e)
    {
        punishments++;
        UpdateLabels();
    }
    private async void PunishmentMinusButtonClicked(object sender, EventArgs e)
    {
        punishments--;
        UpdateLabels();
    }
    private async void PunishmentCompleteButtonClicked(object sender, EventArgs e)
    {
        if (punishments == 0) return;
        Player player = (Player)PlayerPicker.SelectedItem;
        await DataService.ChangePunishmentCompleted(player.id, punishments, mode);
        punishments = 0;
        UpdateLabels();
    }

    private static string[] Ids(params Player?[] players) =>
        players.Where(p => p != null && p.id != "").Select(p => p!.id).Distinct().ToArray();

    private void UpdateLabels()
    {
        Mode1v1Button.BackgroundColor = mode == Mode.OneVsOne ? DataStore.red : DataStore.gray;
        Mode2v2Button.BackgroundColor = mode == Mode.TwoVsTwo ? DataStore.red : DataStore.gray;
        BoardButton.BackgroundColor = board ? DataStore.red : DataStore.gray;
        PlayerCard.IsVisible = OpponentCard.IsVisible = StatsCard.IsVisible = !board;
        BoardSection.IsVisible = board;
        if (board)
        {
            PunishmentSection.IsVisible = false;
            BuildBoard();
            return;
        }

        Player player = (Player)PlayerPicker.SelectedItem;
        if (player == null) return;
        bool two = mode == Mode.TwoVsTwo;
        Player2Picker.IsVisible = Opp2Picker.IsVisible = two;
        Grid.SetColumnSpan(PlayerPicker, two ? 1 : 2);
        Grid.SetColumnSpan(OppPicker, two ? 1 : 2);
        PlayerHeaderLabel.Text = two ? "Team" : "Player";

        // Team (and optional opponent team) of 1 or 2 players; "Anyone" means no opponent filter.
        var team = two ? Ids(player, Player2Picker.SelectedItem as Player) : new[] { player.id };
        var opp1 = OppPicker.SelectedItem as Player;
        string[]? opponent = opp1 == null || opp1.id == "" ? null
            : two ? Ids(opp1, Opp2Picker.SelectedItem as Player) : new[] { opp1.id };
        // Whole 1v1 history of a player also carries the punishments, which are per player, not per opponent.
        bool wholeHistory = !two && opponent == null;
        var stats = wholeHistory ? player.StatsFor(mode) : StatsCalculator.TeamStats(DataStore.Matches, mode, team, opponent);
        PunishmentSection.IsVisible = wholeHistory;

        WinStreakLabel.Text = $"{stats.streak}";

        int played = stats.totalMatchWon + stats.totalMatchLost;
        double winRate = played == 0 ? 0 : (double)stats.totalMatchWon / played;
        WinRateLabel.Text = 
            $"(W:{stats.totalMatchWon}, L:{stats.totalMatchLost}) - {Math.Round(winRate * 100, 1)}%";

        double ratio = stats.totalGoalsConceded == 0 ? 0 : (double)stats.totalGoalsScored / stats.totalGoalsConceded;
        GoalScoredConcededRatioLabel.Text = 
            $"(S:{stats.totalGoalsScored}, C:{stats.totalGoalsConceded}) - {Math.Round(ratio, 1)}";

        double todo = stats.totalPunishmentAssigned - stats.totalPunishmentCompleted;
        PunishmentToDoLabel.Text =
            $"(C:{stats.totalPunishmentCompleted}, A:{stats.totalPunishmentAssigned}) - {todo}";

        PunishmentCounter.Text = punishments.ToString();
        PunishmentCompleteButton.Text = "COMPLETE";
    }

    private record BoardColumn(string Title, Func<Stats, double> Value, Func<Stats, string> Text);
    private const string ToDo = "Punishment to do";
    private static readonly BoardColumn[] BoardColumns =
    {
        new("Win %", WinPct, s => $"{Math.Round(WinPct(s), 1)}%"),
        new("Won", s => s.totalMatchWon, s => $"{s.totalMatchWon}"),
        new("Lost", s => s.totalMatchLost, s => $"{s.totalMatchLost}"),
        new("Played", s => s.totalMatchWon + s.totalMatchLost, s => $"{s.totalMatchWon + s.totalMatchLost}"),
        new("Win streak", s => s.streak, s => $"{s.streak}"),
        new("Goals scored", s => s.totalGoalsScored, s => $"{s.totalGoalsScored}"),
        new("Goals conceded", s => s.totalGoalsConceded, s => $"{s.totalGoalsConceded}"),
        new("Goal ratio", Ratio, s => $"{Math.Round(Ratio(s), 2)}"),
        new(ToDo, s => s.totalPunishmentAssigned - s.totalPunishmentCompleted, s => $"{s.totalPunishmentAssigned - s.totalPunishmentCompleted}"),
    };
    private bool buildingBoard;
    private void OnBoardSortChanged(object sender, EventArgs e)
    {
        if (buildingBoard || BoardSortPicker.SelectedItem is not string title) return;
        sortKey = title;
        BuildBoard();
    }

    // Every player of the current mode, ranked by the chosen property (highest first, equal values share a rank).
    private void BuildBoard()
    {
        // Punishments are 1v1 only.
        var columns = BoardColumns.Where(c => mode == Mode.OneVsOne || c.Title != ToDo).ToList();
        var titles = columns.Select(c => c.Title).ToList();
        buildingBoard = true;
        if (!titles.SequenceEqual((BoardSortPicker.ItemsSource as List<string>) ?? new())) BoardSortPicker.ItemsSource = titles;
        if (!titles.Contains(sortKey)) sortKey = titles[0];
        BoardSortPicker.SelectedItem = sortKey;
        buildingBoard = false;

        var column = columns.First(c => c.Title == sortKey);
        var ranked = DataStore.Players.Select(p => (p, s: p.StatsFor(mode)))
            .OrderByDescending(r => r.s.totalMatchWon + r.s.totalMatchLost > 0) // players without matches go last, unranked
            .ThenByDescending(r => column.Value(r.s)).ThenBy(r => r.p.name).ToList();

        BoardTable.Children.Clear();
        int rank = 0;
        double? previous = null;
        for (int i = 0; i < ranked.Count; i++)
        {
            var (p, s) = ranked[i];
            double value = column.Value(s);
            bool played = s.totalMatchWon + s.totalMatchLost > 0;
            if (previous != value) rank = i + 1;
            previous = value;

            // Nobody who has not played gets a rank or a medal.
            string medal = !played ? "–" : rank switch { 1 => "🥇", 2 => "🥈", 3 => "🥉", _ => $"{rank}." };
            var row = new Grid
            {
                ColumnDefinitions = { new(44), new(52), new(GridLength.Star), new(GridLength.Auto) },
                ColumnSpacing = 10, Padding = new Thickness(10, 8),
            };
            row.Add(new Label { Text = medal, FontSize = played && rank <= 3 ? 28 : 20, TextColor = Colors.White, FontFamily = "CenturyGothicBold",
                                HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center }, 0);
            row.Add(new Image { Source = p.normalImagePath, HeightRequest = 48, WidthRequest = 48, Aspect = Aspect.AspectFit }, 1);
            var names = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center };
            names.Add(new Label { Text = p.name, FontSize = 18, TextColor = Colors.White, FontFamily = "CenturyGothicBold", LineBreakMode = LineBreakMode.TailTruncation });
            names.Add(new Label { Text = $"{s.totalMatchWon}W · {s.totalMatchLost}L · {Math.Round(WinPct(s), 1)}%", FontSize = 12, TextColor = Colors.LightGray });
            row.Add(names, 2);
            row.Add(new Label { Text = column.Text(s), FontSize = 24, TextColor = Colors.White, FontFamily = "CenturyGothicBold", VerticalTextAlignment = TextAlignment.Center }, 3);
            BoardTable.Children.Add(new Border
            {
                Content = row, StrokeThickness = 0,
                BackgroundColor = played && rank == 1 ? Color.FromArgb("#4A3F1A") : Color.FromArgb("#3A3A3A"),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 10 },
            });
        }
    }
    private static double WinPct(Stats s)
    {
        int played = s.totalMatchWon + s.totalMatchLost;
        return played == 0 ? 0 : 100.0 * s.totalMatchWon / played;
    }
    private static double Ratio(Stats s) => s.totalGoalsConceded == 0 ? 0 : (double)s.totalGoalsScored / s.totalGoalsConceded;
}
