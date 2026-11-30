using Csocsesz.Classes;

namespace Csocsesz.ContentPages;

public partial class HistoryPage : ContentPage
{
	public HistoryPage()
	{
		InitializeComponent();
	}
    public class MatchDisplay
    {
        public Match Match { get; set; }
        public Player Winner { get; set; }
        public Player Loser { get; set; }
        public string source {  get; set; }
        public string WinnerNames => TeamNames(Match.winnerId, Match.winnerId2);
        public string LoserNames => TeamNames(Match.loserId, Match.loserId2);
        public static string TeamNames(string id1, string? id2) =>
            string.Join("\n", new[] { id1, id2 }.Where(id => id != null)
                .Select(id => DataStore.Players.FirstOrDefault(p => p.id == id)?.name ?? "?"));
        public Color WinnerColor => 
            Match.winnerSide == Side.red ? DataStore.red : DataStore.blue;
        public Color LoserColor =>
            Match.winnerSide == Side.red ? DataStore.blue : DataStore.red;
        // The mates' pictures (2v2 only), null in 1v1.
        public string? Winner2Path => Match.winnerId2 == null ? null : DataStore.Players.FirstOrDefault(p => p.id == Match.winnerId2)?.normalImagePath;
        public string? Loser2Path => Match.loserId2 == null ? null : DataStore.Players.FirstOrDefault(p => p.id == Match.loserId2)?.sadImagePath;
        public string ResultText => $"{Match.winnerGoals} - {Match.loserGoals}";
        public string DateText => Match.startTime.ToString("MM.dd\nHH:mm");

        public MatchDisplay(Match match, Player winner, Player loser, string source)
        {
            this.Match = match;
            this.Winner = winner;
            this.Loser = loser;
            this.source = source;
        }
    }
    public class MatchGroup : List<MatchDisplay>
    {
        public string Date { get; private set; }

        public MatchGroup(string date, List<MatchDisplay> matches) : base(matches)
        {
            Date = date;
        }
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
    // Filters: mode (null = all) and up to two players that must both appear in the match (any side).
    private Mode? modeFilter = null;
    private bool settingUp;
    private static readonly Player Anyone = new() { id = "", name = "Anyone" };
    private async Task Start()
    {
        var items = new[] { Anyone }.Concat(DataStore.Players).ToList();
        settingUp = true;
        foreach (var picker in new[] { FilterPlayer1, FilterPlayer2, FilterPlayer3, FilterPlayer4 })
        {
            string? keep = (picker.SelectedItem as Player)?.id;
            picker.ItemsSource = items;
            picker.SelectedItem = items.FirstOrDefault(p => p.id == keep) ?? Anyone;
        }
        settingUp = false;
        Refresh();

        Navbar.setButtonColor();
    }
    private void ModeFilterClicked(object sender, EventArgs e)
    {
        modeFilter = sender == Filter1v1Button ? Mode.OneVsOne : sender == Filter2v2Button ? Mode.TwoVsTwo : null;
        Refresh();
    }
    private void OnFilterChanged(object sender, EventArgs e)
    {
        if (!settingUp) Refresh();
    }
    private void Refresh()
    {
        FilterAllButton.BackgroundColor = modeFilter == null ? DataStore.red : Colors.Transparent;
        Filter1v1Button.BackgroundColor = modeFilter == Mode.OneVsOne ? DataStore.red : Colors.Transparent;
        Filter2v2Button.BackgroundColor = modeFilter == Mode.TwoVsTwo ? DataStore.red : Colors.Transparent;
        // Four players only make sense in 2v2; elsewhere the extra two pickers are hidden and ignored.
        bool four = modeFilter == Mode.TwoVsTwo;
        FilterPlayer3.IsVisible = FilterPlayer4.IsVisible = four;
        // Everyone picked must be in the match (any side), the empty slots can be anyone: 1,2,_,4 finds all games with 1, 2 and 4.
        var wanted = new[] { FilterPlayer1, FilterPlayer2, FilterPlayer3, FilterPlayer4 }.Where(p => four || p == FilterPlayer1 || p == FilterPlayer2)
            .Select(p => (p.SelectedItem as Player)?.id).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();

        var displayList = new List<MatchDisplay>();

        foreach (var match in DataStore.Matches)
        {
            if (modeFilter != null && match.mode != modeFilter) continue;
            var inMatch = new[] { match.winnerId, match.winnerId2, match.loserId, match.loserId2 };
            if (!wanted.All(id => inMatch.Contains(id))) continue;
            var winner = DataStore.Players.FirstOrDefault(p => p.id == match.winnerId);
            var loser = DataStore.Players.FirstOrDefault(p => p.id == match.loserId);

            if (winner != null && loser != null)
            {
                displayList.Add(new MatchDisplay(match, winner, loser, match.mode == Mode.TwoVsTwo ? "2v2" : "1v1"));
            }
        }
        var grouped = displayList
            .GroupBy(m => m.Match.startTime.ToString("yyyy. MM. dd."))
            .Select(g => new MatchGroup(g.Key, g.OrderByDescending(x => x.Match.startTime).ToList()))
            .OrderByDescending(g => g.Date) // newest day first
            .ToList();

        MatchesCollectionView.ItemsSource = grouped;
    }
    private async void OnMatchTapped(object sender, EventArgs e)
    {
        var border = (Border)sender;
        var clickedMatch = border.BindingContext as MatchDisplay;

        if (border != null)
        {
            await border.ScaleToAsync(0.95, 50, Easing.CubicOut);
            await border.ScaleToAsync(1.0, 150, Easing.CubicIn);
        }

        if (clickedMatch != null)
        {
            //DisplayAlert("Meccs r�szletei", $"{selectedMatch.Winner.name} nyert {selectedMatch.ResultText} ar�nyban!", "OK");
            DataStore.selectedMatch = clickedMatch.Match;
            await Navigation.PushModalAsync(new SelectedMatchPage());
        }
    }
}