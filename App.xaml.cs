using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using WmfSniffer.Dialogs;
using WmfSniffer.Services;
using WmfSniffer.Windows;

namespace WmfSniffer
{
    public partial class App : Application
    {
        private static readonly List<Window> _openWindows = new();
        private static readonly Dictionary<string, SessionNowPlayingWindow> _sessionWindows = new();
        private static readonly object _lockObject = new();
        private static WmfMonitorService? _monitorService;
        private static int _windowOffsetX = 100;
        private static int _windowOffsetY = 100;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            
            // Parse command line arguments
            bool noLog = e.Args.Contains("--no-log");
            bool noCustom = e.Args.Contains("--no-custom");
            
            // Handle unhandled exceptions
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            // Create the monitor service
            _monitorService = new WmfMonitorService();
            _monitorService.SessionsChanged += OnSessionsChanged;
            _monitorService.StartMonitoring();

            // Create and show persistent windows (unless disabled by flags)
            if (!noLog)
            {
                var eventLogWindow = new EventLogWindow(_monitorService)
                {
                    Left = 650,
                    Top = 100
                };
                RegisterWindow(eventLogWindow);
                eventLogWindow.Show();
            }

            if (!noCustom)
            {
                var manualEventWindow = new ManualEventDialog
                {
                    Left = 100,
                    Top = 750,
                    WindowState = WindowState.Normal
                };
                RegisterWindow(manualEventWindow);
                manualEventWindow.Show();
            }

            // Create windows for existing sessions
            UpdateSessionWindows();
        }

        private static void OnSessionsChanged(object? sender, EventArgs e)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                UpdateSessionWindows();
            });
        }

        private static void UpdateSessionWindows()
        {
            if (_monitorService == null) return;

            lock (_lockObject)
            {
                var currentSessions = _monitorService.AllSessions;
                var currentSessionSources = currentSessions.Select(s => s.Source).Where(s => !string.IsNullOrEmpty(s)).ToList();

                // Close windows for sessions that no longer exist
                var windowsToClose = _sessionWindows.Keys
                    .Where(source => !currentSessionSources.Contains(source))
                    .ToList();

                foreach (var source in windowsToClose)
                {
                    if (_sessionWindows.TryGetValue(source, out var window))
                    {
                        window.Close();
                        _sessionWindows.Remove(source);
                    }
                }

                // Create windows for new sessions
                foreach (var session in currentSessions)
                {
                    if (string.IsNullOrEmpty(session.Source)) continue;

                    if (!_sessionWindows.ContainsKey(session.Source))
                    {
                        var window = new SessionNowPlayingWindow(_monitorService, session.Source, session)
                        {
                            Left = _windowOffsetX,
                            Top = _windowOffsetY
                        };
                        
                        RegisterWindow(window);
                        _sessionWindows[session.Source] = window;
                        window.Show();

                        // Offset next window
                        _windowOffsetX += 420;
                        if (_windowOffsetX > 1400)
                        {
                            _windowOffsetX = 100;
                            _windowOffsetY += 300;
                        }
                    }
                }
            }
        }

        public static void RegisterWindow(Window window)
        {
            lock (_lockObject)
            {
                _openWindows.Add(window);
                window.Closed += (s, e) => UnregisterWindow(window);
            }
        }

        public static void UnregisterWindow(Window window)
        {
            lock (_lockObject)
            {
                _openWindows.Remove(window);
                
                // Remove from session windows if it's a session window
                if (window is SessionNowPlayingWindow sessionWindow)
                {
                    var keyToRemove = _sessionWindows.FirstOrDefault(kvp => kvp.Value == sessionWindow).Key;
                    if (keyToRemove != null)
                    {
                        _sessionWindows.Remove(keyToRemove);
                    }
                }
                
                // Check if all windows are closed
                if (_openWindows.Count == 0)
                {
                    _monitorService?.Dispose();
                    Current.Shutdown();
                }
            }
        }

        public static void CloseWindow(Window window)
        {
            lock (_lockObject)
            {
                if (_openWindows.Contains(window))
                {
                    window.Close();
                }
            }
        }

        public static WmfMonitorService? GetMonitorService()
        {
            return _monitorService;
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            MessageBox.Show($"An error occurred: {e.Exception.Message}\n\nStack trace:\n{e.Exception.StackTrace}", 
                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                MessageBox.Show($"An unhandled error occurred: {ex.Message}\n\nStack trace:\n{ex.StackTrace}", 
                    "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
