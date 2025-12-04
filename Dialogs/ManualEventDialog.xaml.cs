using System;
using System.Windows;
using WmfSniffer.Services;

namespace WmfSniffer.Dialogs
{
    public partial class ManualEventDialog : Window
    {
        public string EventType { get; private set; } = string.Empty;
        public string Description { get; private set; } = string.Empty;
        public MediaInfo? MediaInfo { get; private set; }

        public ManualEventDialog()
        {
            InitializeComponent();
            Closed += ManualEventDialog_Closed;
            ShowInTaskbar = true;
        }

        private void ManualEventDialog_Closed(object? sender, EventArgs e)
        {
            App.CloseWindow(this);
        }

        private void TriggerButton_Click(object sender, RoutedEventArgs e)
        {
            var selectedItem = EventTypeComboBox.SelectedItem as System.Windows.Controls.ComboBoxItem;
            var eventType = selectedItem?.Content?.ToString() ?? "Custom";
            var description = DescriptionTextBox.Text.Trim();

            if (string.IsNullOrEmpty(description))
            {
                description = eventType;
            }

            // Create media info if any fields are filled
            MediaInfo? mediaInfo = null;
            bool hasMediaInfo = !string.IsNullOrWhiteSpace(TitleTextBox.Text) ||
                               !string.IsNullOrWhiteSpace(ArtistTextBox.Text) ||
                               !string.IsNullOrWhiteSpace(AlbumTextBox.Text) ||
                               !string.IsNullOrWhiteSpace(GenreTextBox.Text) ||
                               !string.IsNullOrWhiteSpace(SourceTextBox.Text) ||
                               !string.IsNullOrWhiteSpace(DurationTextBox.Text) ||
                               !string.IsNullOrWhiteSpace(PositionTextBox.Text);

            if (hasMediaInfo)
            {
                mediaInfo = new MediaInfo
                {
                    Title = TitleTextBox.Text.Trim(),
                    Artist = ArtistTextBox.Text.Trim(),
                    Album = AlbumTextBox.Text.Trim(),
                    Genre = GenreTextBox.Text.Trim(),
                    Source = SourceTextBox.Text.Trim(),
                    IsPlaying = IsPlayingCheckBox.IsChecked ?? false
                };

                if (int.TryParse(DurationTextBox.Text, out int durationSeconds) && durationSeconds > 0)
                {
                    mediaInfo.Duration = TimeSpan.FromSeconds(durationSeconds);
                }

                if (int.TryParse(PositionTextBox.Text, out int positionSeconds) && positionSeconds >= 0)
                {
                    mediaInfo.Position = TimeSpan.FromSeconds(positionSeconds);
                }
            }

            // Trigger the event through the monitor service
            var monitorService = App.GetMonitorService();
            if (monitorService != null)
            {
                monitorService.TriggerManualEvent(eventType, description, mediaInfo);
            }
            
            // Clear fields after triggering
            DescriptionTextBox.Clear();
            TitleTextBox.Clear();
            ArtistTextBox.Clear();
            AlbumTextBox.Clear();
            GenreTextBox.Clear();
            SourceTextBox.Clear();
            DurationTextBox.Clear();
            PositionTextBox.Clear();
            IsPlayingCheckBox.IsChecked = false;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            // Clear fields
            DescriptionTextBox.Clear();
            TitleTextBox.Clear();
            ArtistTextBox.Clear();
            AlbumTextBox.Clear();
            GenreTextBox.Clear();
            SourceTextBox.Clear();
            DurationTextBox.Clear();
            PositionTextBox.Clear();
            IsPlayingCheckBox.IsChecked = false;
        }
    }
}
