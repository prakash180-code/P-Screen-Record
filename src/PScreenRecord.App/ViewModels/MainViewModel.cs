namespace PScreenRecord.App.ViewModels;

using System.Windows;
using System.Windows.Input;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using PScreenRecord.App.Views;
using Microsoft.Extensions.DependencyInjection;

public class MainViewModel : ViewModelBase
{
    private readonly HomeViewModel _home;
    private ViewModelBase _currentView = null!;
    private string _title = "P-Screen Record";
    private string _subtitle = "Screen & Audio Recorder";
    private bool _isRecording;
    private string _statusText = "Ready";
    private string _timerText = "00:00:00";
    private string _currentFileName = string.Empty;
    private FloatingControlView? _floatingWindow;
    private bool _floatingDismissed;
    private bool _closingFloatingProgrammatically;

    public ViewModelBase CurrentView
    {
        get => _currentView;
        set => SetProperty(ref _currentView, value);
    }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public string Subtitle
    {
        get => _subtitle;
        set => SetProperty(ref _subtitle, value);
    }

    public bool IsRecording
    {
        get => _isRecording;
        set => SetProperty(ref _isRecording, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public string TimerText
    {
        get => _timerText;
        set => SetProperty(ref _timerText, value);
    }

    public string CurrentFileName
    {
        get => _currentFileName;
        set => SetProperty(ref _currentFileName, value);
    }

    public ICommand NavHomeCommand { get; }
    public ICommand NavRecordingsCommand { get; }
    public ICommand NavSettingsCommand { get; }
    public ICommand NavAboutCommand { get; }
    public ICommand ShowFloatingCommand { get; }

    public MainViewModel()
    {
        NavHomeCommand = new RelayCommand(_ => NavigateHome());
        NavRecordingsCommand = new RelayCommand(_ => NavigateRecordings());
        NavSettingsCommand = new RelayCommand(_ => NavigateSettings());
        NavAboutCommand = new RelayCommand(_ => NavigateAbout());
        ShowFloatingCommand = new RelayCommand(_ => ShowFloatingControls());

        _home = new HomeViewModel(this);
        NavigateHome();
    }

    private void NavigateHome()
    {
        _home.RefreshDisplays();
        CurrentView = _home;
    }
    private void NavigateRecordings() => CurrentView = new RecordingsViewModel();
    private void NavigateSettings() => CurrentView = new SettingsViewModel();
    private void NavigateAbout() => CurrentView = new AboutViewModel();

    // Commands used by the floating control window; they target the same session.
    public Task StartRecordingAsync() => _home.StartRecordingAsync();
    public Task PauseRecordingAsync() => _home.PauseRecordingAsync();
    public Task ResumeRecordingAsync() => _home.ResumeRecordingAsync();
    public Task StopRecordingAsync() => _home.StopRecordingAsync();

    public void ShowFloatingControls()
    {
        var app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.BeginInvoke(new Action(ShowFloatingControls));
            return;
        }

        _floatingDismissed = false;
        if (_floatingWindow != null)
        {
            _floatingWindow.Activate();
            return;
        }

        var window = App.Services.GetRequiredService<FloatingControlView>();
        window.Closed += OnFloatingClosed;
        _floatingWindow = window;
        window.Show();
    }

    private void OnFloatingClosed(object? sender, EventArgs e)
    {
        if (!_closingFloatingProgrammatically)
            _floatingDismissed = true; // user closed it: keep recording, don't pop it back up
        _floatingWindow = null;
    }

    private void CloseFloatingControls()
    {
        var app = Application.Current;
        if (app != null && !app.Dispatcher.CheckAccess())
        {
            app.Dispatcher.BeginInvoke(new Action(CloseFloatingControls));
            return;
        }

        if (_floatingWindow == null) return;
        _closingFloatingProgrammatically = true;
        try { _floatingWindow.Close(); }
        finally
        {
            _closingFloatingProgrammatically = false;
            _floatingWindow = null;
        }
    }

    public void UpdateRecordingStatus(bool recording, string status, string timer, string fileName)
    {
        var wasRecording = IsRecording;
        IsRecording = recording;
        StatusText = status;
        TimerText = timer;
        CurrentFileName = fileName;

        if (recording)
        {
            if (!wasRecording)
                _floatingDismissed = false; // a new take may show the window again

            if (_floatingWindow == null && !_floatingDismissed)
                ShowFloatingControls();
        }
        else
        {
            CloseFloatingControls();
        }
    }
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);

    /// <summary>Forces bound buttons to re-evaluate CanExecute immediately.</summary>
    public void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}
