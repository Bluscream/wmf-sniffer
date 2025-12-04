using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using WmfSniffer.Dialogs;
using WmfSniffer.Services;

namespace WmfSniffer.Windows
{
    public partial class EventLogWindow : Window, INotifyPropertyChanged
    {
        private readonly WmfMonitorService _monitorService;
        private readonly ObservableCollection<MediaEvent> _events = new();

        public EventLogWindow(WmfMonitorService monitorService)
        {
            InitializeComponent();
            DataContext = this;
            
            _monitorService = monitorService;
            _monitorService.EventOccurred += OnEventOccurred;
            
            EventLogDataGrid.ItemsSource = _events;
            
            Loaded += EventLogWindow_Loaded;
            Closed += EventLogWindow_Closed;
        }

        private void EventLogWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Window loaded
        }

        private void EventLogWindow_Closed(object? sender, EventArgs e)
        {
            App.CloseWindow(this);
        }

        public ObservableCollection<MediaEvent> Events => _events;

        private void OnEventOccurred(object? sender, MediaEvent mediaEvent)
        {
            Dispatcher.Invoke(() =>
            {
                _events.Insert(0, mediaEvent);
                if (_events.Count > 500)
                {
                    _events.RemoveAt(_events.Count - 1);
                }
            });
        }

        private void ClearLogButton_Click(object sender, RoutedEventArgs e)
        {
            _events.Clear();
            _monitorService.ClearEvents();
        }


        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
