using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using WmfSniffer.Services;

namespace WmfSniffer.Windows
{
    public partial class SessionNowPlayingWindow : Window, INotifyPropertyChanged
    {
        private readonly WmfMonitorService _monitorService;
        private readonly DispatcherTimer _updateTimer;
        private readonly string _sessionSource;
        private MediaInfo _mediaInfo = new();
        private bool _isSeeking = false;

        public SessionNowPlayingWindow(
            WmfMonitorService monitorService,
            string sessionSource,
            MediaInfo initialMediaInfo
        )
        {
            InitializeComponent();
            DataContext = this;

            _monitorService = monitorService;
            _sessionSource = sessionSource;
            _mediaInfo = initialMediaInfo;

            base.Title = WindowTitle;

            _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _updateTimer.Tick += UpdateTimer_Tick;
            _updateTimer.Start();

            Loaded += SessionNowPlayingWindow_Loaded;
            Closed += SessionNowPlayingWindow_Closed;
        }

        private void SessionNowPlayingWindow_Loaded(object sender, RoutedEventArgs e)
        {
            base.Title = WindowTitle;
            UpdateSeekbarMaximum();
            UpdateMediaInfo();
            UpdatePlayPauseButton();
            UpdateControlsEnabled();
        }

        private void SessionNowPlayingWindow_Closed(object? sender, EventArgs e)
        {
            _updateTimer.Stop();
            App.CloseWindow(this);
        }

        public string WindowTitle => _mediaInfo.Source ?? "Unknown Session";

        public new string Title
        {
            get => WindowTitle;
            set => base.Title = value;
        }

        public string Source
        {
            get => _mediaInfo.Source;
            set
            {
                if (_mediaInfo.Source != value)
                {
                    _mediaInfo.Source = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(WindowTitle));
                    base.Title = WindowTitle;
                }
            }
        }

        public string TrackTitle
        {
            get => _mediaInfo.Title;
            set
            {
                if (_mediaInfo.Title != value)
                {
                    _mediaInfo.Title = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(WindowTitle));
                    OnPropertyChanged(nameof(ArtistTitle));
                }
            }
        }

        public string Artist
        {
            get => _mediaInfo.Artist;
            set
            {
                if (_mediaInfo.Artist != value)
                {
                    _mediaInfo.Artist = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(ArtistTitle));
                }
            }
        }

        public string ArtistTitle
        {
            get
            {
                if (string.IsNullOrEmpty(Artist) && string.IsNullOrEmpty(TrackTitle))
                {
                    return "No track";
                }
                if (string.IsNullOrEmpty(Artist))
                {
                    return TrackTitle ?? "No track";
                }
                if (string.IsNullOrEmpty(TrackTitle))
                {
                    return Artist;
                }
                return $"{Artist} - {TrackTitle}";
            }
        }

        public string Album
        {
            get => _mediaInfo.Album;
            set
            {
                if (_mediaInfo.Album != value)
                {
                    _mediaInfo.Album = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsPlaying
        {
            get => _mediaInfo.IsPlaying;
            set
            {
                if (_mediaInfo.IsPlaying != value)
                {
                    _mediaInfo.IsPlaying = value;
                    OnPropertyChanged();
                    UpdatePlayPauseButton();
                    UpdateStatusIcon();
                }
            }
        }

        public TimeSpan? Position
        {
            get => _mediaInfo.Position;
            set
            {
                if (_mediaInfo.Position != value)
                {
                    _mediaInfo.Position = value;
                    OnPropertyChanged();
                }
            }
        }

        public TimeSpan? Duration
        {
            get => _mediaInfo.Duration;
            set
            {
                if (_mediaInfo.Duration != value)
                {
                    _mediaInfo.Duration = value;
                    OnPropertyChanged();
                    UpdateSeekbarMaximum();
                }
            }
        }

        public double SeekPosition
        {
            get
            {
                if (Duration.HasValue && Duration.Value.TotalSeconds > 0 && Position.HasValue)
                {
                    return (Position.Value.TotalSeconds / Duration.Value.TotalSeconds) * 100.0;
                }
                return 0;
            }
            set
            {
                if (!_isSeeking && Duration.HasValue && Duration.Value.TotalSeconds > 0)
                {
                    var newPosition = TimeSpan.FromSeconds((value / 100.0) * Duration.Value.TotalSeconds);
                    Position = newPosition;
                    OnPropertyChanged();
                }
            }
        }

        private void UpdateTimer_Tick(object? sender, EventArgs e)
        {
            UpdateMediaInfo();
        }

        private void UpdateMediaInfo()
        {
            var allSessions = _monitorService.AllSessions;
            MediaInfo? updatedSession = null;

            foreach (var session in allSessions)
            {
                if (session.Source == _sessionSource)
                {
                    updatedSession = session;
                    break;
                }
            }

            if (updatedSession == null)
            {
                // Session no longer exists, close this window
                Dispatcher.Invoke(() => Close());
                return;
            }

            Dispatcher.Invoke(() =>
            {
                Source = updatedSession.Source;
                TrackTitle = updatedSession.Title;
                Artist = updatedSession.Artist;
                Album = updatedSession.Album;
                IsPlaying = updatedSession.IsPlaying;
                Position = updatedSession.Position;
                Duration = updatedSession.Duration;
                base.Title = WindowTitle;
                
                OnPropertyChanged(nameof(ArtistTitle));
                
                if (!_isSeeking)
                {
                    OnPropertyChanged(nameof(SeekPosition));
                }
            });
        }

        private void UpdateSeekbarMaximum()
        {
            if (Duration.HasValue && Duration.Value.TotalSeconds > 0)
            {
                SeekSlider.Maximum = 100;
            }
            else
            {
                SeekSlider.Maximum = 0;
            }
        }

        private void UpdatePlayPauseButton()
        {
            if (IsPlaying)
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
            if (IsPlaying)
            {
                StatusIcon.Kind = PackIconKind.ChevronRight;
            }
            else if (!string.IsNullOrEmpty(TrackTitle))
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
            bool hasSession = !string.IsNullOrEmpty(_sessionSource);
            PlayPauseButton.IsEnabled = hasSession;
            StopButton.IsEnabled = hasSession;
            NextButton.IsEnabled = hasSession;
            PreviousButton.IsEnabled = hasSession;
        }

        private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.PlayPauseSessionAsync(_sessionSource);
        }

        private async void StopButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.StopSessionAsync(_sessionSource);
        }

        private async void NextButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.NextSessionAsync(_sessionSource);
        }

        private async void PreviousButton_Click(object sender, RoutedEventArgs e)
        {
            await WindowsMediaFoundationHelper.PreviousSessionAsync(_sessionSource);
        }

        private void SeekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isSeeking && Duration.HasValue && Duration.Value.TotalSeconds > 0)
            {
                var newPosition = TimeSpan.FromSeconds((e.NewValue / 100.0) * Duration.Value.TotalSeconds);
                Position = newPosition;
            }
        }

        private void SeekSlider_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            _isSeeking = true;
        }

        private async void SeekSlider_PreviewMouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (Duration.HasValue && Duration.Value.TotalSeconds > 0)
            {
                var newPosition = TimeSpan.FromSeconds((SeekSlider.Value / 100.0) * Duration.Value.TotalSeconds);
                // Note: Windows Media Control API may not support seeking directly
                // This updates the display, but actual seeking depends on the media app
                Position = newPosition;
                _isSeeking = false;
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
