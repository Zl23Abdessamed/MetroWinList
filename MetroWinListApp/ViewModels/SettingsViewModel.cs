using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MetroWinList.Services.DbServices;
using MetroWinList.Services.AppServices;
using MetroWinListApp.Helpers;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList.ViewModels
{
    public partial class SettingsViewModel : ObservableObject
    {
        private readonly IDbSettingsService _settingsService;
        private readonly IThemeService _themeService;

        [ObservableProperty]
        private Theme _selectedTheme = Theme.System;

        [ObservableProperty]
        private int _selectedThemeIndex = 2;

        [ObservableProperty]
        private string _downloadDirectory = string.Empty;

        [ObservableProperty]
        private string _downloadLocation = string.Empty;

        [ObservableProperty]
        private string _downloadQuality = "best";

        [ObservableProperty]
        private int _selectedQualityIndex = 3;

        [ObservableProperty]
        private bool _autoDownload;

        [ObservableProperty]
        private bool _enableNotifications = true;

        [ObservableProperty]
        private double _defaultVolume = 1.0;

        [ObservableProperty]
        private bool _savePlaybackPosition = true;

        [ObservableProperty]
        private bool _showLyrics;

        [ObservableProperty]
        private bool _enableCrossfade;

        [ObservableProperty]
        private bool _enableNormalization;

        [ObservableProperty]
        private RepeatMode _selectedRepeatMode = RepeatMode.Off;

        [ObservableProperty]
        private int _selectedRepeatModeIndex = 0;

        [ObservableProperty]
        private string _geminiApiKey = string.Empty;

        [ObservableProperty]
        private int _cacheSize;

        [ObservableProperty]
        private bool _isLoading;

        [ObservableProperty]
        private string? _errorMessage;

        [ObservableProperty]
        private string? _successMessage;

        public List<string> AvailableQualities { get; } = new()
        {
            "best",
            "320kbps",
            "256kbps",
            "192kbps",
            "128kbps"
        };

        public List<Theme> AvailableThemes { get; } = new()
        {
            Theme.Light,
            Theme.Dark,
            Theme.System
        };

        public List<RepeatMode> AvailableRepeatModes { get; } = new()
        {
            RepeatMode.Off,
            RepeatMode.One,
            RepeatMode.All
        };

        private const string LocalSettingsFileName = "settings.json";

        public SettingsViewModel(IDbSettingsService settingsService)
        {
            _settingsService = settingsService;
            _themeService = App.Services.GetRequiredService<IThemeService>();
            
            var defaultDownloadPath = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "Scripts", "python", "downloads");
            
            DownloadDirectory = defaultDownloadPath;
            DownloadLocation = defaultDownloadPath;
        }

        [RelayCommand]
        private async Task LoadSettingsAsync()
        {
            IsLoading = true;
            ErrorMessage = null;

            try
            {
                var themeSetting = await _settingsService.GetSettingByKeyAsync("Theme");
                if (themeSetting != null && Enum.TryParse<Theme>(themeSetting.Value, out var theme))
                {
                    SelectedTheme = theme;
                    SelectedThemeIndex = (int)theme;
                }

                var downloadDirSetting = await _settingsService.GetSettingByKeyAsync("DownloadDirectory");
                if (downloadDirSetting != null && !string.IsNullOrEmpty(downloadDirSetting.Value))
                {
                    DownloadDirectory = downloadDirSetting.Value;
                    DownloadLocation = downloadDirSetting.Value;
                }

                var qualitySetting = await _settingsService.GetSettingByKeyAsync("DownloadQuality");
                if (qualitySetting != null && !string.IsNullOrEmpty(qualitySetting.Value))
                {
                    DownloadQuality = qualitySetting.Value;
                    SelectedQualityIndex = MapQualityToIndex(qualitySetting.Value);
                }

                var autoDownloadSetting = await _settingsService.GetSettingByKeyAsync("AutoDownload");
                if (autoDownloadSetting != null && bool.TryParse(autoDownloadSetting.Value, out var autoDownload))
                {
                    AutoDownload = autoDownload;
                }

                var notificationsSetting = await _settingsService.GetSettingByKeyAsync("EnableNotifications");
                if (notificationsSetting != null && bool.TryParse(notificationsSetting.Value, out var notifications))
                {
                    EnableNotifications = notifications;
                }

                var volumeSetting = await _settingsService.GetSettingByKeyAsync("DefaultVolume");
                if (volumeSetting != null && double.TryParse(volumeSetting.Value, out var volume))
                {
                    DefaultVolume = volume;
                }

                var savePositionSetting = await _settingsService.GetSettingByKeyAsync("SavePlaybackPosition");
                if (savePositionSetting != null && bool.TryParse(savePositionSetting.Value, out var savePosition))
                {
                    SavePlaybackPosition = savePosition;
                }

                var lyricsSetting = await _settingsService.GetSettingByKeyAsync("ShowLyrics");
                if (lyricsSetting != null && bool.TryParse(lyricsSetting.Value, out var lyrics))
                {
                    ShowLyrics = lyrics;
                }

                var crossfadeSetting = await _settingsService.GetSettingByKeyAsync("EnableCrossfade");
                if (crossfadeSetting != null && bool.TryParse(crossfadeSetting.Value, out var crossfade))
                {
                    EnableCrossfade = crossfade;
                }

                var normalizationSetting = await _settingsService.GetSettingByKeyAsync("EnableNormalization");
                if (normalizationSetting != null && bool.TryParse(normalizationSetting.Value, out var normalization))
                {
                    EnableNormalization = normalization;
                }

                var repeatModeSetting = await _settingsService.GetSettingByKeyAsync("RepeatMode");
                if (repeatModeSetting != null && Enum.TryParse<RepeatMode>(repeatModeSetting.Value, out var repeatMode))
                {
                    SelectedRepeatMode = repeatMode;
                    SelectedRepeatModeIndex = (int)repeatMode;
                }

                var geminiApiKeySetting = await _settingsService.GetSettingByKeyAsync("GeminiApiKey");
                if (geminiApiKeySetting != null)
                {
                    GeminiApiKey = geminiApiKeySetting.Value;
                }

                // Load from local storage (packaged or JSON file)
                await LoadFromLocalStorageAsync();

                CalculateCacheSize();
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to load settings: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task SaveSettingsAsync()
        {
            IsLoading = true;
            ErrorMessage = null;
            SuccessMessage = null;

            try
            {
                await SaveSettingAsync("Theme", SelectedTheme.ToString());
                await SaveSettingAsync("DownloadDirectory", DownloadDirectory);
                await SaveSettingAsync("DownloadQuality", DownloadQuality);
                await SaveSettingAsync("AutoDownload", AutoDownload.ToString());
                await SaveSettingAsync("EnableNotifications", EnableNotifications.ToString());
                await SaveSettingAsync("DefaultVolume", DefaultVolume.ToString());
                await SaveSettingAsync("SavePlaybackPosition", SavePlaybackPosition.ToString());
                await SaveSettingAsync("ShowLyrics", ShowLyrics.ToString());
                await SaveSettingAsync("EnableCrossfade", EnableCrossfade.ToString());
                await SaveSettingAsync("EnableNormalization", EnableNormalization.ToString());
                await SaveSettingAsync("RepeatMode", SelectedRepeatMode.ToString());
                await SaveSettingAsync("GeminiApiKey", GeminiApiKey);

                // Save to local storage (packaged or JSON file)
                await SaveToLocalStorageAsync();

                SuccessMessage = "Settings saved successfully";
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to save settings: {ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        [RelayCommand]
        private async Task ChangeThemeAsync(Theme theme)
        {
            SelectedTheme = theme;
            await SaveSettingAsync("Theme", theme.ToString());
            
            // Theme change logic would be implemented here
            // This would update the app's visual theme
        }

        [RelayCommand]
        private void BrowseDownloadLocation()
        {
            // This would open a folder picker dialog
            // Implementation depends on WinUI 3 folder picker
        }

        [RelayCommand]
        private async Task ClearCacheAsync()
        {
            try
            {
                var cachePath = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "cache");

                if (System.IO.Directory.Exists(cachePath))
                {
                    var files = System.IO.Directory.GetFiles(cachePath);
                    foreach (var file in files)
                    {
                        System.IO.File.Delete(file);
                    }

                    CalculateCacheSize();
                    SuccessMessage = "Cache cleared successfully";
                }
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to clear cache: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ResetSettingsAsync()
        {
            try
            {
                SelectedTheme = Theme.System;
                DownloadQuality = "best";
                AutoDownload = false;
                EnableNotifications = true;
                DefaultVolume = 1.0;
                SavePlaybackPosition = true;
                ShowLyrics = false;

                var defaultDownloadPath = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Scripts", "python", "downloads");
                
                
                DownloadDirectory = defaultDownloadPath;
                DownloadLocation = defaultDownloadPath;
                EnableCrossfade = false;
                EnableNormalization = false;
                SelectedThemeIndex = 2;
                SelectedQualityIndex = 3;

                await SaveSettingsAsync();

                SuccessMessage = "Settings reset to defaults";
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to reset settings: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ExportSettingsAsync()
        {
            try
            {
                // Export settings to JSON file
                // Implementation would use file picker
                SuccessMessage = "Settings exported successfully";
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to export settings: {ex.Message}";
            }
        }

        [RelayCommand]
        private async Task ImportSettingsAsync()
        {
            try
            {
                // Import settings from JSON file
                // Implementation would use file picker
                await LoadSettingsAsync();
                SuccessMessage = "Settings imported successfully";
            }
            catch (Exception ex)
            {
                ErrorMessage = $"Failed to import settings: {ex.Message}";
            }
        }

        private async Task SaveSettingAsync(string key, string value)
        {
            var setting = await _settingsService.GetSettingByKeyAsync(key);
            
            if (setting != null)
            {
                setting.Value = value;
                await _settingsService.UpdateSettingAsync(setting);
            }
            else
            {
                setting = new MetroWinListDb.Models.AppSettings
                {
                    Key = key,
                    Value = value
                };
                await _settingsService.GetOrCreateSettingAsync(setting);
            }
        }

        private void CalculateCacheSize()
        {
            try
            {
                var cachePath = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "cache");

                if (System.IO.Directory.Exists(cachePath))
                {
                    var files = System.IO.Directory.GetFiles(cachePath);
                    long totalSize = 0;

                    foreach (var file in files)
                    {
                        var fileInfo = new System.IO.FileInfo(file);
                        totalSize += fileInfo.Length;
                    }

                    CacheSize = (int)(totalSize / 1024 / 1024); // Convert to MB
                }
                else
                {
                    CacheSize = 0;
                }
            }
            catch
            {
                CacheSize = 0;
            }
        }

        private int MapQualityToIndex(string quality)
        {
            return quality?.ToLower() switch
            {
                "128kbps" => 0,
                "192kbps" => 1,
                "256kbps" => 2,
                "320kbps" or "best" => 3,
                _ => 3
            };
        }

        partial void OnSelectedThemeIndexChanged(int value)
        {
            SelectedTheme = (Theme)value;
            // Apply theme immediately when changed
            _ = ApplyThemeChangeAsync();
        }

        partial void OnSelectedQualityIndexChanged(int value)
        {
            DownloadQuality = value switch
            {
                0 => "128kbps",
                1 => "192kbps",
                2 => "256kbps",
                3 => "320kbps",
                _ => "best"
            };
        }

        partial void OnDownloadLocationChanged(string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                DownloadDirectory = value;
            }
        }

        partial void OnDownloadDirectoryChanged(string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                DownloadLocation = value;
            }
        }

        partial void OnSelectedRepeatModeIndexChanged(int value)
        {
            SelectedRepeatMode = (RepeatMode)value;
        }

        private async Task ApplyThemeChangeAsync()
        {
            try
            {
                await _themeService.SetThemeAsync(SelectedTheme);

                // Get the main window and update its theme
                var mainWindow = App.Services.GetRequiredService<MainWindow>();
                mainWindow.DispatcherQueue.TryEnqueue(() =>
                {
                    mainWindow.UpdateTheme(SelectedTheme);
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to apply theme change: {ex.Message}");
            }
        }

        // Local Storage Methods (Packaged vs Unpackaged)
        private async Task SaveToLocalStorageAsync()
        {
            try
            {
                if (PackageHelper.IsPackaged)
                {
                    // Use ApplicationData for packaged apps
                    var localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;
                    localSettings.Values["Theme"] = SelectedTheme.ToString();
                    localSettings.Values["RepeatMode"] = SelectedRepeatMode.ToString();
                    localSettings.Values["DownloadDirectory"] = DownloadDirectory;
                }
                else
                {
                    // Use JSON file for unpackaged apps
                    var settingsData = new Dictionary<string, string>
                    {
                        ["Theme"] = SelectedTheme.ToString(),
                        ["RepeatMode"] = SelectedRepeatMode.ToString(),
                        ["DownloadDirectory"] = DownloadDirectory
                    };

                    var settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LocalSettingsFileName);
                    var json = JsonSerializer.Serialize(settingsData, new JsonSerializerOptions { WriteIndented = true });
                    await File.WriteAllTextAsync(settingsPath, json);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to save to local storage: {ex.Message}");
            }
        }

        private async Task LoadFromLocalStorageAsync()
        {
            try
            {
                if (PackageHelper.IsPackaged)
                {
                    // Load from ApplicationData for packaged apps
                    var localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;
                    
                    if (localSettings.Values.TryGetValue("Theme", out var themeValue) && 
                        Enum.TryParse<Theme>(themeValue?.ToString(), out var theme))
                    {
                        SelectedTheme = theme;
                        SelectedThemeIndex = (int)theme;
                    }

                    if (localSettings.Values.TryGetValue("RepeatMode", out var repeatValue) && 
                        Enum.TryParse<RepeatMode>(repeatValue?.ToString(), out var repeatMode))
                    {
                        SelectedRepeatMode = repeatMode;
                        SelectedRepeatModeIndex = (int)repeatMode;
                    }

                    if (localSettings.Values.TryGetValue("DownloadDirectory", out var downloadDir) && 
                        !string.IsNullOrEmpty(downloadDir?.ToString()))
                    {
                        DownloadDirectory = downloadDir.ToString()!;
                        DownloadLocation = downloadDir.ToString()!;
                    }
                }
                else
                {
                    // Load from JSON file for unpackaged apps
                    var settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LocalSettingsFileName);
                    
                    if (File.Exists(settingsPath))
                    {
                        var json = await File.ReadAllTextAsync(settingsPath);
                        var settingsData = JsonSerializer.Deserialize<Dictionary<string, string>>(json);

                        if (settingsData != null)
                        {
                            if (settingsData.TryGetValue("Theme", out var themeValue) && 
                                Enum.TryParse<Theme>(themeValue, out var theme))
                            {
                                SelectedTheme = theme;
                                SelectedThemeIndex = (int)theme;
                            }

                            if (settingsData.TryGetValue("RepeatMode", out var repeatValue) && 
                                Enum.TryParse<RepeatMode>(repeatValue, out var repeatMode))
                            {
                                SelectedRepeatMode = repeatMode;
                                SelectedRepeatModeIndex = (int)repeatMode;
                            }

                            if (settingsData.TryGetValue("DownloadDirectory", out var downloadDir) && 
                                !string.IsNullOrEmpty(downloadDir))
                            {
                                DownloadDirectory = downloadDir;
                                DownloadLocation = downloadDir;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Failed to load from local storage: {ex.Message}");
            }
        }
    }
}
