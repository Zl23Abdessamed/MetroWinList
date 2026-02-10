using MetroWinList.Pages;
using MetroWinList.ViewModels;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading.Tasks;
using static MetroWinListDb.Enums.Enums;

namespace MetroWinList
{
    public sealed partial class MainWindow : Window
    {
        private readonly IServiceProvider _serviceProvider;
        private MiniPlayerViewModel _miniPlayerViewModel;

        public MainWindow(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
            this.InitializeComponent();

            // Apply initial theme
            _ = ApplyInitialThemeAsync();

            // Initialize MiniPlayer
            InitializeMiniPlayer();

            // Navigate to Home page by default
            NavigateToPage("Home");
        }

        private async Task ApplyInitialThemeAsync()
        {
            try
            {
                var themeService = _serviceProvider.GetRequiredService<IThemeService>();
                var theme = await themeService.GetCurrentThemeAsync();
                UpdateTheme(theme);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MainWindow] Error applying initial theme: {ex.Message}");
            }
        }

        private void InitializeMiniPlayer()
        {
            // Get services
            _miniPlayerViewModel = _serviceProvider.GetRequiredService<MiniPlayerViewModel>();
            var playbackService = _serviceProvider.GetRequiredService<PlaybackService>();
            
            // Initialize MiniPlayer component with ViewModel and PlaybackService
            MiniPlayerControl.Initialize(_miniPlayerViewModel, playbackService);
        }

        private void MainNavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (args.IsSettingsSelected)
            {
                NavigateToPage("Settings");
            }
            else if (args.SelectedItemContainer is NavigationViewItem item)
            {
                var tag = item.Tag?.ToString();
                if (!string.IsNullOrEmpty(tag))
                {
                    NavigateToPage(tag);
                }
            }
        }

        private void NavigateToPage(string pageTag)
        {
            Type? pageType = pageTag switch
            {
                "Home" => typeof(HomePage),
                "Search" => typeof(SearchPage),
                "YouTubeLink" => typeof(YouTubeLinkPage),
                "Playlists" => typeof(PlaylistsPage),
                "Favorites" => typeof(FavoritesPage),
                "PlayHistory" => typeof(PlayHistoryPage),
                "AiRecommendations" => typeof(AiRecommendationsPage),
                "Downloads" => typeof(DownloadsPage),
                "Settings" => typeof(SettingsPage),
                _ => null
            };

            if (pageType != null && (ContentFrame.Content?.GetType() != pageType))
            {
                object? viewModel = pageTag switch
                {
                    "Home" => CreateHomeViewModel(),
                    "Search" => _serviceProvider.GetRequiredService<SearchViewModel>(),
                    "YouTubeLink" => _serviceProvider.GetRequiredService<YouTubeLinkViewModel>(),
                    "Playlists" => _serviceProvider.GetRequiredService<PlaylistsViewModel>(),
                    "Favorites" => _serviceProvider.GetRequiredService<FavoritesViewModel>(),
                    "PlayHistory" => _serviceProvider.GetRequiredService<PlayHistoryViewModel>(),
                    "AiRecommendations" => _serviceProvider.GetRequiredService<AiRecommendationsViewModel>(),
                    "Downloads" => _serviceProvider.GetRequiredService<DownloadsViewModel>(),
                    "Settings" => _serviceProvider.GetRequiredService<SettingsViewModel>(),
                    _ => null
                };

                ContentFrame.Navigate(pageType, viewModel);
            }
        }

        private HomeViewModel CreateHomeViewModel()
        {
            var dbSongsService = _serviceProvider.GetRequiredService<IDbSongsService>();
            var dbFavoritesService = _serviceProvider.GetRequiredService<IDbFavoriteSongsService>();
            var dbPlaylistsService = _serviceProvider.GetRequiredService<IDbPlaylistsService>();
            var dbDownloadsService = _serviceProvider.GetRequiredService<IDbDownloadsService>();

            var loadDataCommand = new RelayCommand(async () =>
            {
                // Load statistics - simplified for now
                // You can implement actual data loading here
            });

            var navigateToSearchCommand = new RelayCommand(() => NavigateToPage("Search"));
            var navigateToPlaylistsCommand = new RelayCommand(() => NavigateToPage("Playlists"));
            var navigateToFavoritesCommand = new RelayCommand(() => NavigateToPage("Favorites"));

            return new HomeViewModel(
                loadDataCommand,
                navigateToSearchCommand,
                navigateToPlaylistsCommand,
                navigateToFavoritesCommand);
        }

        public void UpdateTheme(Theme theme)
        {
            var themeService = _serviceProvider.GetRequiredService<IThemeService>();
            var elementTheme = themeService.GetElementTheme();

            if (Content is FrameworkElement rootElement)
            {
                rootElement.RequestedTheme = elementTheme;
            }
        }
    }
}

