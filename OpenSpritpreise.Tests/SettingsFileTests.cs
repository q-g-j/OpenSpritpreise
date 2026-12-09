using SettingsHandling;
using SettingsHandling.Models;
using Xunit;

namespace OpenSpritpreise.Tests;

public sealed class SettingsFileTests : IDisposable
{
    private readonly string _dir =
        Path.Combine(Path.GetTempPath(), "OpenSpritpreise.Tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "settings.json");

    private SettingsFileWriter Writer => new(_dir, FilePath);

    private SettingsFileReader Reader => new(FilePath);

    [Fact]
    public async Task RoundTrip_PreservesAllFields()
    {
        Directory.CreateDirectory(_dir);
        var settings = new Settings
        {
            TankerkoenigApiKey = "key-123",
            LastKnownStreet = "Hauptstraße 1",
            LastKnownPostalCode = "80331",
            LastKnownCity = "München",
            LastKnownLatitude = 48.135125,
            LastKnownLongitude = 11.563245,
            LastKnownRadius = "7",
            GasType = "E10",
            SortBy = "Price",
            OpenNowOnly = true
        };

        await Writer.WriteAsync(settings);

        var read = await Reader.ReadAsync();

        Assert.NotNull(read);
        Assert.Equal(settings.TankerkoenigApiKey, read!.TankerkoenigApiKey);
        Assert.Equal(settings.LastKnownStreet, read.LastKnownStreet);
        Assert.Equal(settings.LastKnownPostalCode, read.LastKnownPostalCode);
        Assert.Equal(settings.LastKnownCity, read.LastKnownCity);
        Assert.Equal(settings.LastKnownLatitude, read.LastKnownLatitude);
        Assert.Equal(settings.LastKnownLongitude, read.LastKnownLongitude);
        Assert.Equal(settings.LastKnownRadius, read.LastKnownRadius);
        Assert.Equal(settings.GasType, read.GasType);
        Assert.Equal(settings.SortBy, read.SortBy);
        Assert.Equal(settings.OpenNowOnly, read.OpenNowOnly);

        // The atomic write must not leave its temp file behind.
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public async Task CorruptFile_IsMovedAsideAndReadFallsBackToNull()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(FilePath, "{ this is not json");

        var read = await Reader.ReadAsync();

        Assert.Null(read);
        Assert.False(File.Exists(FilePath));
        Assert.Contains(Directory.GetFiles(_dir), f => f.Contains(".corrupt-"));
    }

    [Fact]
    public async Task MissingFile_ReturnsNull()
    {
        Directory.CreateDirectory(_dir);

        var read = await Reader.ReadAsync();

        Assert.Null(read);
    }

    [Fact]
    public async Task WrittenFile_IsOwnerOnlyOnNonWindows()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Directory.CreateDirectory(_dir);
        await Writer.WriteAsync(new Settings { TankerkoenigApiKey = "key" });

        var mode = File.GetUnixFileMode(FilePath);
        var sharedBits = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
                         | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite,
            mode & (UnixFileMode.UserRead | UnixFileMode.UserWrite));
        Assert.Equal(UnixFileMode.None, mode & sharedBits);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of the test fixture.
        }
    }
}