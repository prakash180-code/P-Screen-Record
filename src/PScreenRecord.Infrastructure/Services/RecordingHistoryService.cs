namespace PScreenRecord.Infrastructure.Services;

using PScreenRecord.Core.Models;

public interface IRecordingHistoryService
{
    IEnumerable<RecordingInfo> GetHistory();
    void Add(RecordingInfo info);
    void Remove(string filePath);
    bool Exists(string filePath);
}

public class RecordingHistoryService : IRecordingHistoryService
{
    private readonly List<RecordingInfo> _history = new();
    private readonly object _lock = new();

    public IEnumerable<RecordingInfo> GetHistory()
    {
        lock (_lock)
        {
            return _history.OrderByDescending(h => h.RecordedAt).ToList();
        }
    }

    public void Add(RecordingInfo info)
    {
        lock (_lock)
        {
            _history.Add(info);
        }
    }

    public void Remove(string filePath)
    {
        lock (_lock)
        {
            _history.RemoveAll(h => string.Equals(h.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool Exists(string filePath)
    {
        lock (_lock)
        {
            return _history.Any(h => string.Equals(h.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
        }
    }
}
