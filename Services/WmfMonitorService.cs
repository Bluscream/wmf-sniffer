using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace WmfSniffer.Services
{
    public class MediaInfo
    {
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string Album { get; set; } = string.Empty;
        public string AlbumArtist { get; set; } = string.Empty;
        public string Genre { get; set; } = string.Empty;
        public TimeSpan? Duration { get; set; }
        public TimeSpan? Position { get; set; }
        public bool IsPlaying { get; set; }
        public string Source { get; set; } = string.Empty;
    }

    public class MediaEvent
    {
        public DateTime Timestamp { get; set; }
        public string EventType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public MediaInfo? MediaInfo { get; set; }
    }

    public class WmfMonitorService : IDisposable
    {
        private readonly List<MediaEvent> _events = new();
        private readonly object _lockObject = new();
        private bool _isMonitoring;
        private CancellationTokenSource? _cancellationTokenSource;
        private Task? _monitoringTask;
        private string _lastSessionId = string.Empty;
        private GlobalSystemMediaTransportControlsSessionPlaybackStatus _lastPlaybackStatus = GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed;

        public event EventHandler<MediaInfo>? MediaInfoChanged;
        public event EventHandler<MediaEvent>? EventOccurred;
        public event EventHandler? SessionsChanged;

        public MediaInfo CurrentMedia { get; private set; } = new();
        public List<MediaInfo> AllSessions { get; private set; } = new();
        public IReadOnlyList<MediaEvent> Events
        {
            get
            {
                lock (_lockObject)
                {
                    return _events.AsReadOnly();
                }
            }
        }

        public void StartMonitoring()
        {
            if (_isMonitoring) return;

            _isMonitoring = true;
            _cancellationTokenSource = new CancellationTokenSource();
            _monitoringTask = Task.Run(() => MonitorLoop(_cancellationTokenSource.Token));
        }

        public void StopMonitoring()
        {
            if (!_isMonitoring) return;

            _isMonitoring = false;
            _cancellationTokenSource?.Cancel();
            _monitoringTask?.Wait(TimeSpan.FromSeconds(5));
        }

        private async Task MonitorLoop(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(500, cancellationToken);
                    CheckMediaSession();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    AddEvent("Error", $"Monitoring error: {ex.Message}", null);
                }
            }
        }

        private void CheckMediaSession()
        {
            try
            {
                var allSessions = WindowsMediaFoundationHelper.GetAllActiveSessions();
                
                // Update all sessions list first
                var sessionsList = allSessions.Select(s => new MediaInfo
                {
                    Title = s.Title ?? string.Empty,
                    Artist = s.Artist ?? string.Empty,
                    Album = s.Album ?? string.Empty,
                    AlbumArtist = s.AlbumArtist ?? string.Empty,
                    Genre = s.Genre ?? string.Empty,
                    Duration = s.Duration,
                    Position = s.Position,
                    IsPlaying = s.IsPlaying,
                    Source = s.Source ?? string.Empty
                }).ToList();

                // Check if sessions list changed (count, items, or playback status)
                var sessionsChanged = sessionsList.Count != AllSessions.Count ||
                    sessionsList.Any(s => 
                    {
                        var existing = AllSessions.FirstOrDefault(a => a.Source == s.Source);
                        return existing == null || 
                               existing.Title != s.Title || 
                               existing.Artist != s.Artist ||
                               existing.IsPlaying != s.IsPlaying ||
                               existing.Position != s.Position;
                    });

                if (sessionsChanged)
                {
                    AllSessions = sessionsList;
                    SessionsChanged?.Invoke(this, EventArgs.Empty);
                }
                
                if (allSessions.Count == 0)
                {
                    // No active sessions
                    if (!string.IsNullOrEmpty(CurrentMedia.Title))
                    {
                        AddEvent("AllSessionsStopped", "All media sessions stopped", null);
                        CurrentMedia = new MediaInfo();
                        MediaInfoChanged?.Invoke(this, CurrentMedia);
                    }
                    _lastSessionId = string.Empty;
                    return;
                }

                // Get the primary (playing) session
                var mediaInfoData = WindowsMediaFoundationHelper.GetCurrentMediaInfo();
                
                if (mediaInfoData != null)
                {
                    // Convert MediaInfoData to MediaInfo
                    var mediaInfo = new MediaInfo
                    {
                        Title = mediaInfoData.Title ?? string.Empty,
                        Artist = mediaInfoData.Artist ?? string.Empty,
                        Album = mediaInfoData.Album ?? string.Empty,
                        AlbumArtist = mediaInfoData.AlbumArtist ?? string.Empty,
                        Genre = mediaInfoData.Genre ?? string.Empty,
                        Duration = mediaInfoData.Duration,
                        Position = mediaInfoData.Position,
                        IsPlaying = mediaInfoData.IsPlaying,
                        Source = mediaInfoData.Source ?? string.Empty
                    };

                    // Check for session changes
                    if (!string.IsNullOrEmpty(mediaInfoData.SessionId) && mediaInfoData.SessionId != _lastSessionId)
                    {
                        if (!string.IsNullOrEmpty(_lastSessionId))
                        {
                            AddEvent("SessionChanged", $"Active session changed to: {mediaInfo.Source}", mediaInfo);
                        }
                        _lastSessionId = mediaInfoData.SessionId ?? string.Empty;
                    }

                    // Check for playback status changes
                    var currentStatus = mediaInfo.IsPlaying 
                        ? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing 
                        : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;
                    
                    if (currentStatus != _lastPlaybackStatus && !string.IsNullOrEmpty(_lastSessionId))
                    {
                        if (currentStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        {
                            AddEvent("PlaybackResumed", $"Playback resumed: {mediaInfo.Title}", mediaInfo);
                        }
                        else if (_lastPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                        {
                            AddEvent("PlaybackPaused", $"Playback paused: {mediaInfo.Title}", mediaInfo);
                        }
                        _lastPlaybackStatus = currentStatus;
                    }
                    else if (string.IsNullOrEmpty(_lastSessionId))
                    {
                        _lastPlaybackStatus = currentStatus;
                    }

                    // Check for track changes
                    if (!MediaInfoEquals(CurrentMedia, mediaInfo))
                    {
                        var previousMedia = CurrentMedia;
                        CurrentMedia = mediaInfo;

                        if (!string.IsNullOrEmpty(previousMedia.Title) && previousMedia.Title != mediaInfo.Title)
                        {
                            AddEvent("TrackChanged", $"Track changed: {mediaInfo.Title} by {mediaInfo.Artist}", mediaInfo);
                        }
                        else if (string.IsNullOrEmpty(previousMedia.Title) && !string.IsNullOrEmpty(mediaInfo.Title))
                        {
                            AddEvent("TrackStarted", $"Track started: {mediaInfo.Title} by {mediaInfo.Artist}", mediaInfo);
                        }

                        MediaInfoChanged?.Invoke(this, mediaInfo);
                    }
                    else
                    {
                        // Update position even if track hasn't changed
                        CurrentMedia = mediaInfo;
                        MediaInfoChanged?.Invoke(this, mediaInfo);
                    }
                }
                else if (!string.IsNullOrEmpty(CurrentMedia.Title))
                {
                    // Had media before but now don't
                    AddEvent("TrackStopped", $"Track stopped: {CurrentMedia.Title}", CurrentMedia);
                    CurrentMedia = new MediaInfo();
                    MediaInfoChanged?.Invoke(this, CurrentMedia);
                    _lastSessionId = string.Empty;
                }

            }
            catch (Exception)
            {
                // Silently handle - media might not be playing
            }
        }

        private bool MediaInfoEquals(MediaInfo a, MediaInfo b)
        {
            return a.Title == b.Title &&
                   a.Artist == b.Artist &&
                   a.Album == b.Album &&
                   a.IsPlaying == b.IsPlaying;
        }


        private void AddEvent(string eventType, string description, MediaInfo? mediaInfo)
        {
            var evt = new MediaEvent
            {
                Timestamp = DateTime.Now,
                EventType = eventType,
                Description = description,
                MediaInfo = mediaInfo
            };

            lock (_lockObject)
            {
                _events.Add(evt);
                if (_events.Count > 1000)
                {
                    _events.RemoveAt(0);
                }
            }

            EventOccurred?.Invoke(this, evt);
        }

        public void ClearEvents()
        {
            lock (_lockObject)
            {
                _events.Clear();
            }
        }

        public void TriggerManualEvent(string eventType, string description, MediaInfo? mediaInfo = null)
        {
            AddEvent(eventType, description, mediaInfo);
            
            // If media info is provided, also update current media
            if (mediaInfo != null)
            {
                CurrentMedia = mediaInfo;
                MediaInfoChanged?.Invoke(this, mediaInfo);
            }
        }

        public void Dispose()
        {
            StopMonitoring();
            _cancellationTokenSource?.Dispose();
        }
    }
}
