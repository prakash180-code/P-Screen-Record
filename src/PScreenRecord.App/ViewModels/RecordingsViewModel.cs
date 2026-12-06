namespace PScreenRecord.App.ViewModels;

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;
using PScreenRecord.Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;

public class RecordingsViewModel : ViewModelBase
{
    private readonly IRecordingHistoryService _history;
    private ObservableCollection<RecordingInfo> _recordings = new();
    private RecordingInfo? _selectedRecording;

    public RecordingInfo? SelectedRecording
    {
        get => _selectedRecording;
        set => SetProperty(ref _selectedRecording, value);
    }

    public ObservableCollection<RecordingInfo> Recordings
    {
        get => _recordings;
        set => SetProperty(ref _recordings, value);
    }

    public ICommand PlayCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand RenameCommand { get; }
    public ICommand RefreshCommand { get; }

    public RecordingsViewModel()
    {
        _history = App.Services.GetRequiredService<IRecordingHistoryService>();
        PlayCommand = new RelayCommand(Play);
        OpenFolderCommand = new RelayCommand(OpenFolder);
        DeleteCommand = new RelayCommand(Delete);
        RenameCommand = new RelayCommand(Rename);
        RefreshCommand = new RelayCommand(_ => Load());

        Load();
    }

    public void Load()
    {
        Recordings = new ObservableCollection<RecordingInfo>(_history.GetHistory());
    }

    private void Play(object? parameter)
    {
        if (parameter is string path && File.Exists(path))
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
    }

    private void OpenFolder(object? parameter)
    {
        if (parameter is string path && File.Exists(path))
        {
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                Process.Start("explorer.exe", folder);
        }
    }

    private void Delete(object? parameter)
    {
        if (parameter is RecordingInfo info)
        {
            try { File.Delete(info.FilePath); } catch { }
            _history.Remove(info.FilePath);
            Load();
        }
    }

    private void Rename(object? parameter)
    {
    }
}
