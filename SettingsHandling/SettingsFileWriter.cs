using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SettingsHandling.Models;

namespace SettingsHandling;

public class SettingsFileWriter(string? settingsFolderFullPath, string? settingsFileFullPath)
    : ISettingsWriter
{
    // Several view models read-modify-write the same file; serialize the writes
    // so concurrent callers cannot interleave (lost updates / torn files).
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    public async Task WriteAsync(Settings? settings)
    {
        if (settings == null) return;

        await WriteLock.WaitAsync();
        try
        {
            if (!Directory.Exists(settingsFolderFullPath))
            {
                Directory.CreateDirectory(settingsFolderFullPath!);
            }

            var settingsJson = JsonConvert.SerializeObject(settings, Formatting.Indented);

            // Write to a temp file and move it over the target: a crash mid-write
            // must not leave a half-written settings.json behind.
            var tempPath = settingsFileFullPath + ".tmp";
            await File.WriteAllTextAsync(tempPath, settingsJson);

            if (!OperatingSystem.IsWindows())
            {
                // The file holds the Tankerkönig API key: owner-only access.
                File.SetUnixFileMode(tempPath,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            File.Move(tempPath, settingsFileFullPath!, overwrite: true);
        }
        finally
        {
            WriteLock.Release();
        }
    }
}