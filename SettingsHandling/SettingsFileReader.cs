using System;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SettingsHandling.Models;

namespace SettingsHandling;

public class SettingsFileReader(string? settingsFileFullPath) : ISettingsReader
{
    public async Task<Settings?> ReadAsync()
    {
        Settings? settings = null;

        if (!File.Exists(settingsFileFullPath))
        {
            return settings;
        }

        try
        {
            using var streamReader = new StreamReader(settingsFileFullPath!);
            var settingsJson = await streamReader.ReadToEndAsync();

            settings = JsonConvert.DeserializeObject<Settings>(settingsJson);
        }
        catch (Exception)
        {
            // Corrupt file (e.g. a crash during a write): move it aside for
            // forensics and fall back to "no settings".
            try
            {
                var corruptPath = settingsFileFullPath + ".corrupt-" +
                    DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
                File.Move(settingsFileFullPath!, corruptPath);
            }
            catch (Exception)
            {
                // Best-effort; the result stays null either way.
            }

            settings = null;
        }

        return settings;
    }
}