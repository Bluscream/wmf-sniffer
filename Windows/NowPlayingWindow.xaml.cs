using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using WmfSniffer.Services;

namespace WmfSniffer.Windows
{
    public partial class NowPlayingWindow : Window, INotifyPropertyChanged
    {
        private readonly WmfMonitorService _monitorService;
        private readonly DispatcherTimer _updateTimer;
        private MediaInfo _selectedMedia = new();
        private readonly ObservableCollection<SessionDisplayItem> _sessions = new();

        public NowPlayingWindow(WmfMonitorService monitorService)
        {
            InitializeComponent();
            DataContext = this;
            
            _monitorService = monitorService;
            _monitorService.SessionsChanged += OnSessionsChanged;
            
            SessionComboBox.ItemsSource = _sessions;
            
            _updateTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _updateTimer.Tick += UpdateTimer_Tick;
            _updateTimer.Start();
            
            Loaded += NowPlayingWindow_Loaded;
            Closed += NowPlayingWindow_Closed;
        }

        private void NowPlayingWindow_Loaded(object sender, RoutedEventArgs e)
        {
            RefreshSessions();
            UpdatePlayPauseButton();
            UpdateControlsEnabled();
        }

        private void NowPlayingWindow_Closed(object? sender, EventArgs e)
        {
            _updateTimer.Stop();
            App.CloseWindow(this);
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

        private void UpdateTimer_Tick(object? sender, EventArgs e)
        {
            RefreshSessions();
            
            if (SessionComboBox.SelectedItem is SessionDisplayItem selectedItem)
            {
                var updatedSession = _monitorService.AllSessions
                    .FirstOrDefault(s => s.Source == selectedItem.MediaInfo.Source);
                
                if (updatedSession != null)
                {
                    selectedItem.MediaInfo = updatedSession;
                    if (SessionComboBox.SelectedItem == selectedItem)
                    {
                        SelectedMedia = updatedSession;
                    }
                }
                else
                {
                    if (_sessions.Count > 0)
                    {
                        SessionComboBox.SelectedItem = _sessions[0];
                    }
                    else
                    {
                        SelectedMedia = new MediaInfo();
                    }
                }
            }
            else if (_sessions.Count > 0 && SessionComboBox.SelectedItem == null)
            {
                SessionComboBox.SelectedItem = _sessions[0];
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

        private void UpdateControlsEnabled()
        {
            bool hasSession = !string.IsNullOrEmpty(SelectedMedia.Source);
            PlayPauseButton.IsEnabled = hasSession;
            StopButton.IsEnabled = hasSession;
            NextButton.IsEnabled = hasSession;
            PreviousButton.IsEnabled = hasSession;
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
    }

    public class SessionDisplayItem
    {
        public MediaInfo MediaInfo { get; set; } = new();
        public string DisplayName => string.IsNullOrEmpty(MediaInfo.Title) 
            ? $"{MediaInfo.Source} (No track)" 
            : $"{MediaInfo.Title} - {MediaInfo.Artist}";
        public string StatusText => MediaInfo.IsPlaying ? "Playing" : "Paused";
    }

    public partial class NowPlayingWindow
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
