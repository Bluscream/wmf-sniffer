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
        private readonly Dictionary<string, GlobalSystemMediaTransportControlsSession> _trackedSessions = new();
        private bool _isMonitoring;
        private CancellationTokenSource? _cancellationTokenSource;
        private Task? _monitoringTask;
        private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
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

        public async void StartMonitoring()
        {
            if (_isMonitoring) return;

            _isMonitoring = true;
            
            try
            {
                // Get the session manager
                _sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                
                // Subscribe to session manager events
                _sessionManager.CurrentSessionChanged += SessionManager_CurrentSessionChanged;
                _sessionManager.SessionsChanged += SessionManager_SessionsChanged;
                
                // Track existing sessions
                await Task.Run(async () =>
                {
                    await Task.Delay(500); // Give sessions time to initialize
                    await InitializeSessions();
                });
                
                // Start polling loop for position updates (events don't fire for position changes)
                _cancellationTokenSource = new CancellationTokenSource();
                _monitoringTask = Task.Run(() => MonitorLoop(_cancellationTokenSource.Token));
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"Failed to start GSMTC monitoring: {ex.Message}", null);
                _isMonitoring = false;
            }
        }
        
        private async Task InitializeSessions()
        {
            try
            {
                if (_sessionManager == null) return;
                
                var sessions = _sessionManager.GetSessions();
                if (sessions == null) return;
                
                foreach (var session in sessions)
                {
                    await TrackSession(session);
                }
                
                // Update sessions list
                UpdateSessionsList();
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"Failed to initialize sessions: {ex.Message}", null);
            }
        }
        
        private async Task TrackSession(GlobalSystemMediaTransportControlsSession session)
        {
            try
            {
                var sessionId = session.SourceAppUserModelId;
                if (string.IsNullOrEmpty(sessionId) || _trackedSessions.ContainsKey(sessionId))
                    return;
                
                _trackedSessions[sessionId] = session;
                
                // Subscribe to session events
                session.MediaPropertiesChanged += Session_MediaPropertiesChanged;
                session.PlaybackInfoChanged += Session_PlaybackInfoChanged;
                session.TimelinePropertiesChanged += Session_TimelinePropertiesChanged;
                
                // Get initial media info
                await UpdateSessionMediaInfo(session);
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"Failed to track session: {ex.Message}", null);
            }
        }
        
        private void UntrackSession(string sessionId)
        {
            if (_trackedSessions.TryGetValue(sessionId, out var session))
            {
                _trackedSessions.Remove(sessionId);
                AddEvent("SessionRemoved", $"Session removed: {sessionId}", null);
            }
        }
        
        private async void SessionManager_CurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
        {
            try
            {
                var currentSession = sender.GetCurrentSession();
                if (currentSession != null)
                {
                    await TrackSession(currentSession);
                    await UpdateSessionMediaInfo(currentSession);
                }
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"CurrentSessionChanged error: {ex.Message}", null);
            }
        }
        
        private async void SessionManager_SessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
        {
            try
            {
                if (sender == null) return;
                
                var currentSessions = sender.GetSessions();
                if (currentSessions == null) return;
                
                var currentSessionIds = currentSessions.Select(s => s.SourceAppUserModelId).Where(id => !string.IsNullOrEmpty(id)).ToHashSet();
                var trackedSessionIds = _trackedSessions.Keys.ToHashSet();
                
                // Remove sessions that no longer exist
                foreach (var trackedId in trackedSessionIds)
                {
                    if (!currentSessionIds.Contains(trackedId))
                    {
                        UntrackSession(trackedId);
                    }
                }
                
                // Add new sessions
                foreach (var session in currentSessions)
                {
                    var sessionId = session.SourceAppUserModelId;
                    if (!string.IsNullOrEmpty(sessionId) && !_trackedSessions.ContainsKey(sessionId))
                    {
                        await TrackSession(session);
                    }
                }
                
                UpdateSessionsList();
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"SessionsChanged error: {ex.Message}", null);
            }
        }
        
        private async void Session_MediaPropertiesChanged(GlobalSystemMediaTransportControlsSession session, MediaPropertiesChangedEventArgs args)
        {
            try
            {
                if (session != null)
                {
                    AddEvent("GSMTC_MediaPropertiesChanged", $"Media properties changed for: {session.SourceAppUserModelId}", null);
                    await UpdateSessionMediaInfo(session);
                }
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"MediaPropertiesChanged error: {ex.Message}", null);
            }
        }
        
        private async void Session_PlaybackInfoChanged(GlobalSystemMediaTransportControlsSession session, PlaybackInfoChangedEventArgs args)
        {
            try
            {
                if (session != null)
                {
                    AddEvent("GSMTC_PlaybackInfoChanged", $"Playback info changed for: {session.SourceAppUserModelId}", null);
                    await UpdateSessionMediaInfo(session);
                }
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"PlaybackInfoChanged error: {ex.Message}", null);
            }
        }
        
        private async void Session_TimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession session, TimelinePropertiesChangedEventArgs args)
        {
            try
            {
                if (session != null)
                {
                    // Timeline changes are frequent (position updates), so we don't log every one
                    await UpdateSessionMediaInfo(session);
                }
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"TimelinePropertiesChanged error: {ex.Message}", null);
            }
        }
        
        private async Task UpdateSessionMediaInfo(GlobalSystemMediaTransportControlsSession session)
        {
            try
            {
                var mediaProperties = await session.TryGetMediaPropertiesAsync();
                var playbackInfo = session.GetPlaybackInfo();
                var timelineProperties = session.GetTimelineProperties();
                
                if (mediaProperties == null || playbackInfo == null) return;
                
                var mediaInfo = new MediaInfo
                {
                    Title = mediaProperties.Title ?? string.Empty,
                    Artist = mediaProperties.Artist ?? string.Empty,
                    Album = mediaProperties.AlbumTitle ?? string.Empty,
                    AlbumArtist = mediaProperties.AlbumArtist ?? string.Empty,
                    Genre = string.Join(", ", mediaProperties.Genres ?? new List<string>()),
                    Duration = timelineProperties?.EndTime - timelineProperties?.StartTime,
                    Position = timelineProperties?.Position,
                    IsPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                    Source = session.SourceAppUserModelId ?? string.Empty
                };
                
                // Check for changes and fire events
                ProcessMediaInfoChange(mediaInfo, session.SourceAppUserModelId ?? string.Empty, playbackInfo.PlaybackStatus);
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"UpdateSessionMediaInfo error: {ex.Message}", null);
            }
        }
        
        private void ProcessMediaInfoChange(MediaInfo mediaInfo, string sessionId, GlobalSystemMediaTransportControlsSessionPlaybackStatus playbackStatus)
        {
            // Check for session changes
            if (!string.IsNullOrEmpty(sessionId) && sessionId != _lastSessionId)
            {
                if (!string.IsNullOrEmpty(_lastSessionId))
                {
                    AddEvent("SessionChanged", $"Active session changed to: {mediaInfo.Source}", mediaInfo);
                }
                _lastSessionId = sessionId;
            }
            
            // Check for playback status changes
            if (playbackStatus != _lastPlaybackStatus && !string.IsNullOrEmpty(_lastSessionId))
            {
                if (playbackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    AddEvent("PlaybackResumed", $"Playback resumed: {mediaInfo.Title}", mediaInfo);
                }
                else if (_lastPlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    AddEvent("PlaybackPaused", $"Playback paused: {mediaInfo.Title}", mediaInfo);
                }
                else if (playbackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped)
                {
                    AddEvent("PlaybackStopped", $"Playback stopped: {mediaInfo.Title}", mediaInfo);
                }
                _lastPlaybackStatus = playbackStatus;
            }
            else if (string.IsNullOrEmpty(_lastSessionId))
            {
                _lastPlaybackStatus = playbackStatus;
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
        
        private void UpdateSessionsList()
        {
            try
            {
                var sessionsList = new List<MediaInfo>();
                
                foreach (var kvp in _trackedSessions)
                {
                    try
                    {
                        var session = kvp.Value;
                        var mediaProperties = session.TryGetMediaPropertiesAsync().AsTask().Result;
                        var playbackInfo = session.GetPlaybackInfo();
                        var timelineProperties = session.GetTimelineProperties();
                        
                        if (mediaProperties != null && playbackInfo != null)
                        {
                            sessionsList.Add(new MediaInfo
                            {
                                Title = mediaProperties.Title ?? string.Empty,
                                Artist = mediaProperties.Artist ?? string.Empty,
                                Album = mediaProperties.AlbumTitle ?? string.Empty,
                                AlbumArtist = mediaProperties.AlbumArtist ?? string.Empty,
                                Genre = string.Join(", ", mediaProperties.Genres ?? new List<string>()),
                                Duration = timelineProperties?.EndTime - timelineProperties?.StartTime,
                                Position = timelineProperties?.Position,
                                IsPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                                Source = session.SourceAppUserModelId ?? string.Empty
                            });
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
                
                // Check if sessions list changed
                var sessionsChanged = sessionsList.Count != AllSessions.Count ||
                    sessionsList.Any(s => 
                    {
                        var existing = AllSessions.FirstOrDefault(a => a.Source == s.Source);
                        return existing == null || 
                               existing.Title != s.Title || 
                               existing.Artist != s.Artist ||
                               existing.IsPlaying != s.IsPlaying;
                    });
                
                if (sessionsChanged)
                {
                    AllSessions = sessionsList;
                    SessionsChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                AddEvent("Error", $"UpdateSessionsList error: {ex.Message}", null);
            }
        }

        public void StopMonitoring()
        {
            if (!_isMonitoring) return;

            _isMonitoring = false;
            
            // Unsubscribe from events
            if (_sessionManager != null)
            {
                _sessionManager.CurrentSessionChanged -= SessionManager_CurrentSessionChanged;
                _sessionManager.SessionsChanged -= SessionManager_SessionsChanged;
            }
            
            // Clear tracked sessions
            _trackedSessions.Clear();
            
            _cancellationTokenSource?.Cancel();
            _monitoringTask?.Wait(TimeSpan.FromSeconds(5));
        }

        private async Task MonitorLoop(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(1000, cancellationToken); // Update position every second
                    UpdateSessionsList(); // Update position and other properties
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
