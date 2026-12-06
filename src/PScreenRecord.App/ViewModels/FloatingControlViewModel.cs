namespace PScreenRecord.App.ViewModels;

using System.Windows.Input;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using Microsoft.Extensions.DependencyInjection;

public class FloatingControlViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly IRecordingPipeline _pipeline;
    private string _timerText = "00:00:00";
    private string _statusText = "Ready";
    private bool _isRecording;
    private bool _isPaused;
    private RecordingState _state = RecordingState.Idle;

    public string TimerText
    {
        get => _timerText;
        set => SetProperty(ref _timerText, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public bool IsRecording
    {
        get => _isRecording;
        set => SetProperty(ref _isRecording, value);
    }

    public bool IsPaused
    {
        get => _isPaused;
        set => SetProperty(ref _isPaused, value);
    }

    /// <summary>True while a take exists (recording or paused), so Stop stays usable.</summary>
    public bool IsActive => _state is RecordingState.Recording or RecordingState.Paused;

    public ICommand StartCommand { get; }
    public ICommand PauseCommand { get; }
    public ICommand ResumeCommand { get; }
    public ICommand StopCommand { get; }

    public FloatingControlViewModel(MainViewModel main)
    {
        _main = main;
        _pipeline = App.Services.GetRequiredService<IRecordingPipeline>();
        _pipeline.StateChanged += OnStateChanged;
        _pipeline.DurationChanged += OnDurationChanged;

        StartCommand = new RelayCommand(_ => _ = _main.StartRecordingAsync(), _ => !IsActive);
        PauseCommand = new RelayCommand(_ => _ = _main.PauseRecordingAsync(), _ => _state == RecordingState.Recording);
        ResumeCommand = new RelayCommand(_ => _ = _main.ResumeRecordingAsync(), _ => _state == RecordingState.Paused);
        StopCommand = new RelayCommand(_ => _ = _main.StopRecordingAsync(), _ => IsActive);

        SyncFromPipeline(_pipeline.State);
    }

    private void OnStateChanged(object? sender, RecordingState state)
    {
        SyncFromPipeline(state);
    }

    private void SyncFromPipeline(RecordingState state)
    {
        _state = state;
        IsRecording = state == RecordingState.Recording;
        IsPaused = state == RecordingState.Paused;
        StatusText = state switch
        {
            RecordingState.Recording => "Recording",
            RecordingState.Paused => "Paused",
            RecordingState.Stopped => "Stopping",
            _ => "Ready"
        };
        if (state is RecordingState.Idle or RecordingState.Stopped)
            TimerText = "00:00:00";

        // CanExecute depends on state, so re-evaluate all four buttons now.
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnDurationChanged(object? sender, TimeSpan duration)
    {
        TimerText = duration.ToString(@"hh\:mm\:ss");
    }
}
