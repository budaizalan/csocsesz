using Csocsesz.Classes;
using Csocsesz.ContentViews;

namespace Csocsesz.ContentPages
{
    public partial class PlayPage : ContentPage
    {
        public PlayPage()
        {
            InitializeComponent();
        }
        protected override async void OnAppearing()
        {
            base.OnAppearing();

            await Task.Yield();

            try
            {
                await DataService.Loading;
                RedPicker.ItemsSource = BluePicker.ItemsSource = DataStore.Players;
                // Teammate pickers can stay on "—" to play 2v1 (or 1v1 inside the 2v2 mode).
                var withNone = new[] { None }.Concat(DataStore.Players).ToList();
                Red2Picker.ItemsSource = Blue2Picker.ItemsSource = withNone;
                RedPicker.SelectedItem = AppSettings.playerRed;
                BluePicker.SelectedItem = AppSettings.playerBlue;
                Red2Picker.SelectedItem = (object?)AppSettings.playerRed2 ?? None;
                Blue2Picker.SelectedItem = (object?)AppSettings.playerBlue2 ?? None;
                ShowMode();
                Navbar.setButtonColor();
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Error", ex.Message, "OK");
            }
        }
        private static readonly Player None = new() { id = "", name = "—" };
        private void ShowMode()
        {
            bool two = AppSettings.mode == Mode.TwoVsTwo;
            Mode1v1Button.BackgroundColor = two ? DataStore.gray : DataStore.red;
            Mode2v2Button.BackgroundColor = two ? DataStore.red : DataStore.gray;
            Red2Picker.IsVisible = two;
            Blue2Picker.IsVisible = two;
            // 1v1: the single picker takes the whole row.
            Grid.SetColumnSpan(RedPicker, two ? 1 : 2);
            Grid.SetColumnSpan(BluePicker, two ? 1 : 2);
        }
        private void ModeButtonClicked(object sender, EventArgs e)
        {
            AppSettings.mode = sender == Mode2v2Button ? Mode.TwoVsTwo : Mode.OneVsOne;
            ShowMode();
        }
        private void SwapTeamsButtonClicked(object sender, EventArgs e)
        {
            (RedPicker.SelectedItem, BluePicker.SelectedItem) = (BluePicker.SelectedItem, RedPicker.SelectedItem);
            (Red2Picker.SelectedItem, Blue2Picker.SelectedItem) = (Blue2Picker.SelectedItem, Red2Picker.SelectedItem);
        }
        private async void LiveGameButtonClicked(object sender, EventArgs e)
        {
            var red = RedPicker.SelectedItem as Player;
            var blue = BluePicker.SelectedItem as Player;
            var red2 = Red2Picker.SelectedItem as Player;
            var blue2 = Blue2Picker.SelectedItem as Player;
            if (red2 == None) red2 = null;
            if (blue2 == None) blue2 = null;
            bool two = AppSettings.mode == Mode.TwoVsTwo;

            // In 2v2 the mates are optional (2v1 is fine); whoever is picked must be a different player.
            var chosen = (two ? new[] { red, red2, blue, blue2 } : new[] { red, blue }).Where(p => p != null).ToList();
            if (red == null || blue == null || chosen.Distinct().Count() != chosen.Count)
            {
                await DisplayAlertAsync("Teams", "Pick a player for both sides, all different.", "OK");
                return;
            }
            AppSettings.playerRed = red!;
            AppSettings.playerBlue = blue!;
            AppSettings.playerRed2 = two ? red2 : null;
            AppSettings.playerBlue2 = two ? blue2 : null;
            await Navigation.PushModalAsync(new LiveGamePage());
        }
    }
}
