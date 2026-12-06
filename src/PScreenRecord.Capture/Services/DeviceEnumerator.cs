namespace PScreenRecord.Capture.Services;

using PScreenRecord.Core.Interfaces;
using PScreenRecord.Core.Models;

public class DeviceEnumerator : IDeviceEnumerator
{
    public IEnumerable<AudioDeviceInfo> GetMicrophoneDevices()
    {
        using var enumerator = new NAudio.CoreAudioApi.MMDeviceEnumerator();
        foreach (var device in enumerator.EnumerateAudioEndPoints(NAudio.CoreAudioApi.DataFlow.Capture, NAudio.CoreAudioApi.DeviceState.Active))
        {
            yield return new AudioDeviceInfo
            {
                Id = device.ID,
                Name = device.FriendlyName,
                IsDefault = device.ID == enumerator.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Capture, NAudio.CoreAudioApi.Role.Multimedia).ID
            };
        }
    }

    public IEnumerable<DisplayInfo> GetDisplays()
    {
        var service = new ScreenCaptureService();
        return service.GetDisplays();
    }
}
