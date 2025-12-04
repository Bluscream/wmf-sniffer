using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace WmfSniffer.Services
{
    public class MediaInfoData
    {
        public string? Title { get; set; }
        public string? Artist { get; set; }
        public string? Album { get; set; }
        public string? AlbumArtist { get; set; }
        public string? Genre { get; set; }
        public TimeSpan? Duration { get; set; }
        public TimeSpan? Position { get; set; }
        public bool IsPlaying { get; set; }
        public string? Source { get; set; }
        public string? SessionId { get; set; }
    }

    public static class WindowsMediaFoundationHelper
    {
        public static MediaInfoData? GetCurrentMediaInfo()
        {
            try
            {
                var sessionManager = GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().Result;
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return null;
                }

                // Prioritize playing sessions, then paused, then others
                var sortedSessions = sessions
                    .OrderByDescending(s =>
                    {
                        try
                        {
                            var playbackInfo = s.GetPlaybackInfo();
                            if (playbackInfo == null) return 0;
                            
                            return playbackInfo.PlaybackStatus switch
                            {
                                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => 3,
                                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => 2,
                                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => 1,
                                _ => 0
                            };
                        }
                        catch
                        {
                            return 0;
                        }
                    })
                    .ToList();

                foreach (var session in sortedSessions)
                {
                    try
                    {
                        var mediaProperties = session.TryGetMediaPropertiesAsync().AsTask().Result;
                        var playbackInfo = session.GetPlaybackInfo();
                        var timelineProperties = session.GetTimelineProperties();

                        if (mediaProperties != null && playbackInfo != null)
                        {
                            // Only return if there's actual media content
                            if (!string.IsNullOrWhiteSpace(mediaProperties.Title) || 
                                !string.IsNullOrWhiteSpace(mediaProperties.Artist))
                            {
                                return new MediaInfoData
                                {
                                    Title = mediaProperties.Title,
                                    Artist = mediaProperties.Artist,
                                    Album = mediaProperties.AlbumTitle,
                                    AlbumArtist = mediaProperties.AlbumArtist,
                                    Genre = string.Join(", ", mediaProperties.Genres),
                                    Duration = timelineProperties?.EndTime - timelineProperties?.StartTime,
                                    Position = timelineProperties?.Position,
                                    IsPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                                    Source = session.SourceAppUserModelId,
                                    SessionId = session.SourceAppUserModelId
                                };
                            }
                        }
                    }
                    catch
                    {
                        // Continue to next session if this one fails
                        continue;
                    }
                }
            }
            catch (Exception)
            {
                // Return null if unable to get media info
            }

            return null;
        }

        public static List<MediaInfoData> GetAllActiveSessions()
        {
            var sessionsList = new List<MediaInfoData>();
            
            try
            {
                var sessionManager = GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask().Result;
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return sessionsList;
                }

                foreach (var session in sessions)
                {
                    try
                    {
                        var mediaProperties = session.TryGetMediaPropertiesAsync().AsTask().Result;
                        var playbackInfo = session.GetPlaybackInfo();
                        var timelineProperties = session.GetTimelineProperties();

                        if (mediaProperties != null && playbackInfo != null)
                        {
                            sessionsList.Add(new MediaInfoData
                            {
                                Title = mediaProperties.Title,
                                Artist = mediaProperties.Artist,
                                Album = mediaProperties.AlbumTitle,
                                AlbumArtist = mediaProperties.AlbumArtist,
                                Genre = string.Join(", ", mediaProperties.Genres),
                                Duration = timelineProperties?.EndTime - timelineProperties?.StartTime,
                                Position = timelineProperties?.Position,
                                IsPlaying = playbackInfo.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                                Source = session.SourceAppUserModelId,
                                SessionId = session.SourceAppUserModelId
                            });
                        }
                    }
                    catch
                    {
                        // Continue to next session if this one fails
                        continue;
                    }
                }
            }
            catch (Exception)
            {
                // Return empty list if unable to get sessions
            }

            return sessionsList;
        }

        public static async Task<bool> PlayPauseAsync()
        {
            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                // Prioritize playing/paused sessions
                var sortedSessions = sessions
                    .OrderByDescending(s =>
                    {
                        try
                        {
                            var playbackInfo = s.GetPlaybackInfo();
                            if (playbackInfo == null) return 0;
                            
                            return playbackInfo.PlaybackStatus switch
                            {
                                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => 3,
                                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => 2,
                                _ => 1
                            };
                        }
                        catch
                        {
                            return 0;
                        }
                    })
                    .ToList();

                foreach (var session in sortedSessions)
                {
                    try
                    {
                        var playbackInfo = session.GetPlaybackInfo();
                        if (playbackInfo != null)
                        {
                            var result = await session.TryTogglePlayPauseAsync();
                            if (result)
                            {
                                return true;
                            }
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> StopAsync()
        {
            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                // Stop all active sessions
                bool anyStopped = false;
                foreach (var session in sessions)
                {
                    try
                    {
                        var result = await session.TryStopAsync();
                        if (result)
                        {
                            anyStopped = true;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }

                return anyStopped;
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> NextAsync()
        {
            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                // Prioritize playing sessions
                var sortedSessions = sessions
                    .OrderByDescending(s =>
                    {
                        try
                        {
                            var playbackInfo = s.GetPlaybackInfo();
                            return playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 1 : 0;
                        }
                        catch
                        {
                            return 0;
                        }
                    })
                    .ToList();

                foreach (var session in sortedSessions)
                {
                    try
                    {
                        var result = await session.TrySkipNextAsync();
                        if (result)
                        {
                            return true;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> PreviousAsync()
        {
            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                // Prioritize playing sessions
                var sortedSessions = sessions
                    .OrderByDescending(s =>
                    {
                        try
                        {
                            var playbackInfo = s.GetPlaybackInfo();
                            return playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 1 : 0;
                        }
                        catch
                        {
                            return 0;
                        }
                    })
                    .ToList();

                foreach (var session in sortedSessions)
                {
                    try
                    {
                        var result = await session.TrySkipPreviousAsync();
                        if (result)
                        {
                            return true;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> PlayPauseSessionAsync(string? sessionSource)
        {
            if (string.IsNullOrEmpty(sessionSource))
            {
                return await PlayPauseAsync();
            }

            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                foreach (var session in sessions)
                {
                    try
                    {
                        if (session.SourceAppUserModelId == sessionSource)
                        {
                            var result = await session.TryTogglePlayPauseAsync();
                            return result;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> StopSessionAsync(string? sessionSource)
        {
            if (string.IsNullOrEmpty(sessionSource))
            {
                return await StopAsync();
            }

            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                foreach (var session in sessions)
                {
                    try
                    {
                        if (session.SourceAppUserModelId == sessionSource)
                        {
                            var result = await session.TryStopAsync();
                            return result;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> NextSessionAsync(string? sessionSource)
        {
            if (string.IsNullOrEmpty(sessionSource))
            {
                return await NextAsync();
            }

            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                foreach (var session in sessions)
                {
                    try
                    {
                        if (session.SourceAppUserModelId == sessionSource)
                        {
                            var result = await session.TrySkipNextAsync();
                            return result;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }

        public static async Task<bool> PreviousSessionAsync(string? sessionSource)
        {
            if (string.IsNullOrEmpty(sessionSource))
            {
                return await PreviousAsync();
            }

            try
            {
                var sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var sessions = sessionManager.GetSessions();

                if (sessions == null || sessions.Count == 0)
                {
                    return false;
                }

                foreach (var session in sessions)
                {
                    try
                    {
                        if (session.SourceAppUserModelId == sessionSource)
                        {
                            var result = await session.TrySkipPreviousAsync();
                            return result;
                        }
                    }
                    catch
                    {
                        continue;
                    }
                }
            }
            catch
            {
            }

            return false;
        }
    }
}
