using Csocsesz.Classes;

namespace Csocsesz.ContentPages;

public partial class StatsPage : ContentPage
{
    private int punishments = 0;
    private Mode mode = AppSettings.mode;
    private bool board = false;                 // leaderboard instead of one player/team
    private string sortKey = "Win %";
    private bool sortDesc = true;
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

    // Every player of the current mode, sortable by any column.
    private void BuildBoard()
    {
        var columns = new (string title, double width, Func<Player, Stats, IComparable> value, Func<Player, Stats, string> text)[]
        {
            ("Player", 110, (p, s) => p.name.ToLower(), (p, s) => p.name),
            ("Played", 60, (p, s) => s.totalMatchWon + s.totalMatchLost, (p, s) => $"{s.totalMatchWon + s.totalMatchLost}"),
            ("Won", 50, (p, s) => s.totalMatchWon, (p, s) => $"{s.totalMatchWon}"),
            ("Lost", 50, (p, s) => s.totalMatchLost, (p, s) => $"{s.totalMatchLost}"),
            ("Win %", 60, (p, s) => WinPct(s), (p, s) => $"{Math.Round(WinPct(s), 1)}"),
            ("Streak", 60, (p, s) => s.streak, (p, s) => $"{s.streak}"),
            ("Scored", 60, (p, s) => s.totalGoalsScored, (p, s) => $"{s.totalGoalsScored}"),
            ("Conc.", 55, (p, s) => s.totalGoalsConceded, (p, s) => $"{s.totalGoalsConceded}"),
            ("S/C", 50, (p, s) => Ratio(s), (p, s) => $"{Math.Round(Ratio(s), 1)}"),
            ("To do", 55, (p, s) => s.totalPunishmentAssigned - s.totalPunishmentCompleted, (p, s) => $"{s.totalPunishmentAssigned - s.totalPunishmentCompleted}"),
        };
        // Punishments are 1v1 only.
        if (mode == Mode.TwoVsTwo) columns = columns[..^1];
        if (!columns.Any(c => c.title == sortKey)) sortKey = "Win %";

        BoardTable.Children.Clear();
        var header = new HorizontalStackLayout { Spacing = 4 };
        foreach (var c in columns)
        {
            var title = c.title;
            var button = new Button
            {
                Text = title + (title == sortKey ? (sortDesc ? " ▼" : " ▲") : ""),
                WidthRequest = c.width, HeightRequest = 40, Padding = 0, FontSize = 11,
                BackgroundColor = title == sortKey ? DataStore.red : DataStore.gray, TextColor = Colors.White,
            };
            button.Clicked += (_, _) =>
            {
                sortDesc = title == sortKey ? !sortDesc : title != "Player"; // names start A-Z, numbers high first
                sortKey = title;
                BuildBoard();
            };
            header.Children.Add(button);
        }
        BoardTable.Children.Add(header);

        var sortColumn = columns.First(c => c.title == sortKey);
        var rows = DataStore.Players.Select(p => (p, s: p.StatsFor(mode))).ToList();
        var sorted = sortDesc ? rows.OrderByDescending(r => sortColumn.value(r.p, r.s)) : rows.OrderBy(r => sortColumn.value(r.p, r.s));
        foreach (var (p, s) in sorted)
        {
            var row = new HorizontalStackLayout { Spacing = 4 };
            foreach (var c in columns)
                row.Children.Add(new Label
                {
                    Text = c.text(p, s), WidthRequest = c.width, FontSize = 14, TextColor = Colors.White,
                    HorizontalTextAlignment = c.title == "Player" ? TextAlignment.Start : TextAlignment.Center,
                    LineBreakMode = LineBreakMode.TailTruncation,
                });
            BoardTable.Children.Add(row);
        }
    }
    private static double WinPct(Stats s)
    {
        int played = s.totalMatchWon + s.totalMatchLost;
        return played == 0 ? 0 : 100.0 * s.totalMatchWon / played;
    }
    private static double Ratio(Stats s) => s.totalGoalsConceded == 0 ? 0 : (double)s.totalGoalsScored / s.totalGoalsConceded;
}
