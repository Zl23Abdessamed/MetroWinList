using MetroWinList.Services.DbServices;
using MetroWinListApp.Helpers;
using Microsoft.UI.Xaml;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList.Services.AppServices
{
    public interface IThemeService
    {
        Task<Theme> GetCurrentThemeAsync();
        Task SetThemeAsync(Theme theme);
        ElementTheme GetElementTheme();
        event EventHandler<Theme>? ThemeChanged;
    }

    public class ThemeService : IThemeService
    {
        private readonly IDbSettingsService _settingsService;
        private const string ThemeSettingKey = "Theme";
        private const string LocalSettingsFileName = "settings.json";
        private Theme _currentTheme = Theme.System;

        public event EventHandler<Theme>? ThemeChanged;

        public ThemeService(IDbSettingsService settingsService)
        {
            _settingsService = settingsService;
        }

        public async Task<Theme> GetCurrentThemeAsync()
        {
            try
            {
                // First try to load from database
                var themeSetting = await _settingsService.GetSettingByKeyAsync(ThemeSettingKey);
                if (themeSetting != null && Enum.TryParse<Theme>(themeSetting.Value, out var theme))
                {
                    _currentTheme = theme;
                    return theme;
                }

                // Then try local storage
                theme = await LoadFromLocalStorageAsync();
                if (theme != Theme.System || themeSetting != null)
                {
                    _currentTheme = theme;
                    return theme;
                }

                // Default to System theme
                _currentTheme = Theme.System;
                return Theme.System;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ThemeService] Error getting theme: {ex.Message}");
                return Theme.System;
            }
        }

        public async Task SetThemeAsync(Theme theme)
        {
            try
            {
                _currentTheme = theme;

                // Save to database
                var setting = await _settingsService.GetSettingByKeyAsync(ThemeSettingKey);
                if (setting != null)
                {
                    setting.Value = theme.ToString();
                    await _settingsService.UpdateSettingAsync(setting);
                }
                else
                {
                    await _settingsService.GetOrCreateSettingAsync(new MetroWinListDb.Models.AppSettings
                    {
                        Key = ThemeSettingKey,
                        Value = theme.ToString()
                    });
                }

                // Save to local storage
                await SaveToLocalStorageAsync(theme);

                // Notify listeners
                ThemeChanged?.Invoke(this, theme);

                Debug.WriteLine($"[ThemeService] Theme set to: {theme}");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ThemeService] Error setting theme: {ex.Message}");
            }
        }

        public ElementTheme GetElementTheme()
        {
            return _currentTheme switch
            {
                Theme.Light => ElementTheme.Light,
                Theme.Dark => ElementTheme.Dark,
                Theme.System => ElementTheme.Default,
                _ => ElementTheme.Default
            };
        }

        private async Task<Theme> LoadFromLocalStorageAsync()
        {
            try
            {
                if (PackageHelper.IsPackaged)
                {
                    var localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;
                    if (localSettings.Values.TryGetValue(ThemeSettingKey, out var themeValue) &&
                        Enum.TryParse<Theme>(themeValue?.ToString(), out var theme))
                    {
                        return theme;
                    }
                }
                else
                {
                    var settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LocalSettingsFileName);
                    if (File.Exists(settingsPath))
                    {
                        var json = await File.ReadAllTextAsync(settingsPath);
                        var settingsData = JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, string>>(json);

                        if (settingsData != null && settingsData.TryGetValue(ThemeSettingKey, out var themeValue) &&
                            Enum.TryParse<Theme>(themeValue, out var theme))
                        {
                            return theme;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ThemeService] Error loading from local storage: {ex.Message}");
            }

            return Theme.System;
        }

        private async Task SaveToLocalStorageAsync(Theme theme)
        {
            try
            {
                if (PackageHelper.IsPackaged)
                {
                    var localSettings = Windows.Storage.ApplicationData.Current.LocalSettings;
                    localSettings.Values[ThemeSettingKey] = theme.ToString();
                }
                else
                {
                    var settingsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, LocalSettingsFileName);
                    System.Collections.Generic.Dictionary<string, string> settingsData;

                    if (File.Exists(settingsPath))
                    {
                        var json = await File.ReadAllTextAsync(settingsPath);
                        settingsData = JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, string>>(json)
                            ?? new System.Collections.Generic.Dictionary<string, string>();
                    }
                    else
                    {
                        settingsData = new System.Collections.Generic.Dictionary<string, string>();
                    }

                    settingsData[ThemeSettingKey] = theme.ToString();
                    var newJson = JsonSerializer.Serialize(settingsData, new JsonSerializerOptions { WriteIndented = true });
                    await File.WriteAllTextAsync(settingsPath, newJson);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ThemeService] Error saving to local storage: {ex.Message}");
            }
        }
    }
}
