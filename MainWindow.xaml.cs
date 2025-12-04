using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using WmfSniffer.Dialogs;
using WmfSniffer.Services;

namespace WmfSniffer
{
    public class SessionDisplayItem
    {
        public MediaInfo MediaInfo { get; set; } = new();
        public string DisplayName =>
            string.IsNullOrEmpty(MediaInfo.Title)
                ? $"{MediaInfo.Source} (No track)"
                : $"{MediaInfo.Title} - {MediaInfo.Artist}";
        public string StatusText => MediaInfo.IsPlaying ? "Playing" : "Paused";
    }

    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private readonly WmfMonitorService _monitorService;
        private readonly DispatcherTimer _updateTimer;
        private MediaInfo _selectedMedia = new();
        private readonly ObservableCollection<MediaEvent> _events = new();
        private readonly ObservableCollection<SessionDisplayItem> _sessions = new();

        public ObservableCollection<MediaEvent> Events => _events;

        public MainWindow()
        {
            try
            {
                InitializeComponent();
                DataContext = this;

                _monitorService = new WmfMonitorService();
                _monitorService.EventOccurred += OnEventOccurred;
                _monitorService.SessionsChanged += OnSessionsChanged;

                EventLogDataGrid.DataContext = this;
            EventLogDataGrid.ItemsSource = _events;
                SessionComboBox.ItemsSource = _sessions;

                _updateTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1)
                };
                _updateTimer.Tick += UpdateTimer_Tick;
                _updateTimer.Start();

                _monitorService.StartMonitoring();

                Loaded += MainWindow_Loaded;
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error initializing window: {ex.Message}\n\n{ex.StackTrace}",
                    "Initialization Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                throw;
            }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            RefreshSessions();
            UpdatePlayPauseButton();
            UpdateControlsEnabled();
        }

        public MediaInfo SelectedMedia
        {
            get => _selectedMedia;
            set
            {
                _selectedMedia = value;
                OnPropertyChanged();
                UpdatePlayPauseButton();
                UpdateStatusIcon();
                UpdateControlsEnabled();
            }
        }

        private void UpdateControlsEnabled()
        {
            bool hasSession = !string.IsNullOrEmpty(SelectedMedia.Source);
            PlayPauseButton.IsEnabled = hasSession;
            StopButton.IsEnabled = hasSession;
            NextButton.IsEnabled = hasSession;
            PreviousButton.IsEnabled = hasSession;
        }

        private void OnSessionsChanged(object? sender, EventArgs e)
        {
            Dispatcher.Invoke(() =>
            {
                RefreshSessions();
            });
        }

        private void RefreshSessions()
        {
            var currentSelection = SessionComboBox.SelectedItem as SessionDisplayItem;
            var currentSource = currentSelection?.MediaInfo.Source;

            _sessions.Clear();

            var allSessions = _monitorService.AllSessions;
            foreach (var session in allSessions)
            {
                _sessions.Add(new SessionDisplayItem { MediaInfo = session });
            }

            // Restore selection if possible
            if (!string.IsNullOrEmpty(currentSource))
            {
                var item = _sessions.FirstOrDefault(s => s.MediaInfo.Source == currentSource);
                if (item != null)
                {
                    SessionComboBox.SelectedItem = item;
                    return;
                }
            }

            // Select first session if available
            if (_sessions.Count > 0 && SessionComboBox.SelectedItem == null)
            {
                SessionComboBox.SelectedItem = _sessions[0];
            }
            else if (_sessions.Count == 0)
            {
                SelectedMedia = new MediaInfo();
            }
        }

        private void SessionComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SessionComboBox.SelectedItem is SessionDisplayItem selectedItem)
            {
                SelectedMedia = selectedItem.MediaInfo;
            }
            else
            {
                SelectedMedia = new MediaInfo();
            }
        }


        private void OnEventOccurred(object? sender, MediaEvent mediaEvent)
        {
            Dispatcher.Invoke(() =>
            {
                _events.Insert(0, mediaEvent);
                if (_events.Count > 500)
                {
                    _events.RemoveAt(_events.Count - 1);
                }
                
                // Refresh sessions when events occur to update status
                RefreshSessions();
            });
        }

        private void UpdateTimer_Tick(object? sender, EventArgs e)
        {
            // Refresh sessions periodically
            RefreshSessions();

            // Update selected media if it's still in the list
            if (SessionComboBox.SelectedItem is SessionDisplayItem selectedItem)
            {
                var updatedSession = _monitorService.AllSessions.FirstOrDefault(s =>
                    s.Source == selectedItem.MediaInfo.Source
                );

                if (updatedSession != null)
                {
                    selectedItem.MediaInfo = updatedSession;
                    if (SessionComboBox.SelectedItem == selectedItem)
                    {
                        SelectedMedia = updatedSession;
                    }
                }
            }

            OnPropertyChanged(nameof(SelectedMedia));
        }

        private void UpdatePlayPauseButton()
        {
            if (SelectedMedia.IsPlaying)
            {
                PlayPauseIcon.Kind = PackIconKind.Pause;
            }
            else
            {
                PlayPauseIcon.Kind = PackIconKind.Play;
            }
        }

        private void UpdateStatusIcon()
        {
            if (SelectedMedia.IsPlaying)
            {
                StatusIcon.Kind = PackIconKind.Play;
            }
            else if (!string.IsNullOrEmpty(SelectedMedia.Title))
            {
                StatusIcon.Kind = PackIconKind.Pause;
            }
            else
            {
                StatusIcon.Kind = PackIconKind.Stop;
            }
        }

        private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.PlayPauseSessionAsync(SelectedMedia.Source);
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.StopSessionAsync(SelectedMedia.Source);
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.NextSessionAsync(SelectedMedia.Source);
        }

        private async void PreviousButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.PreviousSessionAsync(SelectedMedia.Source);
        }

        private void ClearLogButton_Click(object sender, RoutedEventArgs e)
        {
            _events.Clear();
            _monitorService.ClearEvents();
        }

        private void TriggerEventButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ManualEventDialog { Owner = this };

            if (dialog.ShowDialog() == true)
            {
                _monitorService.TriggerManualEvent(
                    dialog.EventType,
                    dialog.Description,
                    dialog.MediaInfo
                );
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _updateTimer.Stop();
            _monitorService?.Dispose();
            base.OnClosed(e);
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
