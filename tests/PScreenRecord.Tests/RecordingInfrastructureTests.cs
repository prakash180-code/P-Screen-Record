namespace PScreenRecord.Tests;

using PScreenRecord.Core.Models;
using PScreenRecord.Infrastructure.Paths;

public class RecordingInfrastructureTests
{
    [Fact]
    public void UniquePath_AppendsSequentialSuffixes()
    {
        var folder = Path.Combine(Path.GetTempPath(), "psr-uniquepath-" + Guid.NewGuid().ToString("N"));
        try
        {
            const string baseName = "PSR_20261207_004500";

            var first = UniquePath.Create(folder, baseName, ".mp4");
            var second = UniquePath.Create(folder, baseName, ".mp4");
            var third = UniquePath.Create(folder, baseName, ".mp4");

            Assert.Equal(baseName + ".mp4", Path.GetFileName(first));
            Assert.Equal(baseName + "_001.mp4", Path.GetFileName(second));
            Assert.Equal(baseName + "_002.mp4", Path.GetFileName(third));
            Assert.True(File.Exists(first) && File.Exists(second) && File.Exists(third));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void UniquePath_NormalizesExtension()
    {
        var folder = Path.Combine(Path.GetTempPath(), "psr-uniquepath-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = UniquePath.Create(folder, "PSR_20261207_004500", "mp4");
            Assert.Equal("PSR_20261207_004500.mp4", Path.GetFileName(path));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void DisplayInfo_Label_IncludesIndexPrimaryAndResolution()
    {
        var display = new DisplayInfo { Index = 2, Width = 1920, Height = 1080, IsPrimary = true };
        Assert.Equal("Display 2 - Primary - 1920 x 1080", display.Label);

        var secondary = new DisplayInfo { Index = 3, Width = 1366, Height = 768 };
        Assert.Equal("Display 3 - 1366 x 768", secondary.Label);
    }

    [Fact]
    public void RecordingConfiguration_HasSelectedDisplayBounds()
    {
        var config = new RecordingConfiguration
        {
            DisplayDeviceName = @"\\.\DISPLAY2",
            DisplayLeft = -1920,
            DisplayTop = 0,
            DisplayWidth = 1920,
            DisplayHeight = 1080
        };

        Assert.Equal(-1920, config.DisplayLeft);
        Assert.Equal(1920, config.DisplayWidth);
        Assert.Equal(1080, config.DisplayHeight);
    }
}
