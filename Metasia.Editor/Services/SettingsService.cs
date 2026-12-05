using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Metasia.Editor.Models;
using Metasia.Editor.Models.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Metasia.Editor.Services
{
    public class SettingsService : ISettingsService
    {
        private readonly string _settingsFilePath;
        private readonly string _settingsDirectory;
        private readonly object _lock = new();
        private readonly ILogger<SettingsService> _logger;

        public EditorSettings CurrentSettings { get; private set; } = new();
        public event Action? SettingsChanged;

        private const string SETTINGS_FILE_NAME = "settings.json";

        public SettingsService(ILogger<SettingsService>? logger = null)
        {
            _logger = logger ?? NullLogger<SettingsService>.Instance;
            _settingsDirectory = MetasiaPaths.AppDataDirectory;
            Directory.CreateDirectory(_settingsDirectory);
            _settingsFilePath = Path.Combine(_settingsDirectory, SETTINGS_FILE_NAME);
        }

        public async Task LoadAsync()
        {
            await Task.Run(() =>
            {
                lock (_lock)
                {
                    if (File.Exists(_settingsFilePath))
                    {
                        try
                        {
                            var json = File.ReadAllText(_settingsFilePath);
                            var settings = JsonSerializer.Deserialize<EditorSettings>(json);
                            if (settings is not null)
                            {
                                CurrentSettings = settings;
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "設定ファイルを読み込めませんでした。");
                        }
                    }
                }
            });
        }

        public async Task SaveAsync()
        {
            bool success = false;
            await Task.Run(() =>
            {
                lock (_lock)
                {
                    try
                    {
                        Directory.CreateDirectory(_settingsDirectory);
                        var json = JsonSerializer.Serialize(CurrentSettings, new JsonSerializerOptions
                        {
                            WriteIndented = true
                        });
                        File.WriteAllText(_settingsFilePath, json);
                        success = true;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "設定ファイルを保存できませんでした。");
                    }
                }
            });

            if (success)
            {
                SettingsChanged?.Invoke();
            }
        }

        public void UpdateSettings(EditorSettings settings)
        {
            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(_settingsDirectory);
                    var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                    var tempFilePath = _settingsFilePath + ".tmp";
                    File.WriteAllText(tempFilePath, json);
                    File.Move(tempFilePath, _settingsFilePath, true);
                    CurrentSettings = settings;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "設定ファイルを保存できませんでした。");
                    return;
                }
            }

            SettingsChanged?.Invoke();
        }

        public async Task UpdateSettingsAsync(EditorSettings settings)
        {
            await Task.Run(() => UpdateSettings(settings));
        }

        public void UpdateSettingsSilent(EditorSettings settings)
        {
            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(_settingsDirectory);
                    var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                    var tempFilePath = _settingsFilePath + ".tmp";
                    File.WriteAllText(tempFilePath, json);
                    File.Move(tempFilePath, _settingsFilePath, true);
                    CurrentSettings = settings;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "設定ファイルを保存できませんでした。");
                    return;
                }
            }
        }

        public void NotifySettingsChanged()
        {
            SettingsChanged?.Invoke();
        }
    }
}
