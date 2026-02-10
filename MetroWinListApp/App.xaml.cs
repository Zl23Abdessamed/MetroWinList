using MetroWinListDb.Data;
using MetroWinList.Services.AppServices;
using MetroWinList.Services.DbServices;
using MetroWinList.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using System;
using System.Diagnostics;
using System.IO;
using Path = System.IO.Path;
using System.Threading.Tasks;
using MetroWinListApp.Helpers;
namespace MetroWinList
{
    public partial class App : Application
    {
        public static IServiceProvider Services { get; private set; } = null!;
        private Window? _window;
        private bool _isShuttingDown = false;

        public App()
        {
            InitializeComponent();
            ConfigureServices();
            var isPackaged = PackageHelper.IsPackaged;
            Debug.WriteLine($"[APP.xaml.cs : Packaaaaaaaaaaaaaaaaaaaaaaaaage::::]Is application running as packaged: {isPackaged}");
        }

        private static async Task InitializeDb()
        {
            try
            {
                using var scope = Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.EnsureDeletedAsync();
                await db.Database.EnsureCreatedAsync();
            }
            catch(Exception err)
            {
                Debug.WriteLine(err);
            }
        }

        private static void ConfigureServices()
        {
            var services = new ServiceCollection();

            // SQLite database path
            var dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MetroWinList",
                "app.db"
            );

            Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite($"Data Source={dbPath}")
            );

            // Services will be fully configured in OnLaunched when DispatcherQueue is available
            Services = services.BuildServiceProvider();
        }

        protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            // Get DispatcherQueue from the UI thread and recreate services with it
            var dispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            
            // Update services to include DispatcherQueue
            var services = new ServiceCollection();

            // SQLite database path
            var dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MetroWinList",
                "app.db"
            );

            Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite($"Data Source={dbPath}")
            );

            // Register DbServices
            services.AddScoped<IDbPlayHistoryService, DbPlayHistoryService>();
            services.AddScoped<IDbDownloadsService, DbDownloadsService>();
            services.AddScoped<IDbFavoriteSongsService, DbFavoriteSongsService>();
            services.AddScoped<IDbSettingsService, DbSettingsService>();
            services.AddScoped<IDbSongsService, DbSongsService>();
            services.AddScoped<IDbPlaylistsService, DbPlaylistsService>();
            services.AddScoped<IDbPlaybackQueueService, DbPlaybackQueueService>();
            services.AddScoped<IDbAiRecommendationsService, DbAiRecommendationsService>();

            // Register DispatcherQueue from the UI thread
            services.AddSingleton(dispatcherQueue);

            // Register App Services as Singletons
            services.AddSingleton<PythonWorkerService>();
            services.AddSingleton<PlaybackService>();
            services.AddSingleton<AiRecommendationsService>();
            services.AddSingleton<IThemeService, ThemeService>();

            // Register ViewModels as Transient (new instance per navigation)
            services.AddTransient<SearchViewModel>();
            services.AddTransient<DownloadsViewModel>();
            services.AddTransient<FavoritesViewModel>();
            services.AddTransient<PlayHistoryViewModel>();
            services.AddTransient<PlaylistsViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<YouTubeLinkViewModel>();
            services.AddTransient<AiRecommendationsViewModel>();

            // Register MiniPlayerViewModel as Singleton (shared across all pages)
            services.AddSingleton<MiniPlayerViewModel>();

            // Register MainWindow
            services.AddSingleton<MainWindow>();

            Services = services.BuildServiceProvider();

            // Initialize database after services are configured
            await InitializeDb();

            _window = Services.GetRequiredService<MainWindow>();
            
            // Subscribe to window closed event to cleanup
            _window.Closed += OnWindowClosed;
            
            _window.Activate();
            
            // Apply theme after window is activated (so content is loaded)
            await ApplyThemeAsync();

            // Start Python worker
            var pythonWorker = Services.GetRequiredService<PythonWorkerService>();
            var pythonStarted = await pythonWorker.StartAsync();
            if (!pythonStarted)
            {
                Debug.WriteLine("Failed to start Python worker.");
            }
            else
            {
                // Warm up the Python worker in the background to prevent first request timeout
                // This is fire-and-forget - we don't await it to avoid blocking UI startup
                _ = Task.Run(async () =>
                {
                    await Task.Delay(500); // Small delay to let the worker fully initialize
                    await pythonWorker.WarmUpAsync();
                });
                Debug.WriteLine("Python worker started successfully. Warm-up initiated.");
            }
        }

        private async Task ApplyThemeAsync()
        {
            try
            {
                var themeService = Services.GetRequiredService<IThemeService>();
                var theme = await themeService.GetCurrentThemeAsync();
                var elementTheme = themeService.GetElementTheme();

                // Apply theme to MainWindow
                if (_window is MainWindow mainWindow)
                {
                    mainWindow.DispatcherQueue.TryEnqueue(() =>
                    {
                        // Try to get the root Grid from MainWindow
                        if (mainWindow.Content is FrameworkElement rootElement)
                        {
                            rootElement.RequestedTheme = elementTheme;
                        }
                    });
                }

                Debug.WriteLine($"[App] Theme applied: {theme} (ElementTheme: {elementTheme})");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[App] Error applying theme: {ex.Message}");
            }
        }

        private void OnWindowClosed(object sender, WindowEventArgs args)
        {
            if (_isShuttingDown) return;
            _isShuttingDown = true;

            Debug.WriteLine("[App] Window closing - cleaning up resources...");

            try
            {
                // Dispose PlaybackService (which will dispose MpvPlayerService)
                var playbackService = Services.GetService<PlaybackService>();
                if (playbackService != null)
                {
                    Debug.WriteLine("[App] Disposing PlaybackService...");
                    playbackService.Dispose();
                }

                // Stop Python worker
                var pythonWorker = Services.GetService<PythonWorkerService>();
                if (pythonWorker != null)
                {
                    Debug.WriteLine("[App] Stopping Python worker...");
                    pythonWorker.Stop();
                }

                Debug.WriteLine("[App] Cleanup completed");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[App] Error during cleanup: {ex.Message}");
            }
        }
    }
}

