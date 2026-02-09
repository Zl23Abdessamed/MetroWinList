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

namespace MetroWinList
{
    public partial class App : Application
    {
        public static IServiceProvider Services { get; private set; } = null!;
        private Window? _window;

        public App()
        {
            InitializeComponent();
            ConfigureServices();
        }

        private static async Task InitializeDb()
        {
            try
            {
                using var scope = Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                //await db.Database.EnsureDeletedAsync();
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

            // Register DispatcherQueue from the UI thread
            services.AddSingleton(dispatcherQueue);

            // Register App Services as Singletons
            services.AddSingleton<PythonWorkerService>();
            services.AddSingleton<PlaybackService>();

            // Register ViewModels as Transient (new instance per navigation)
            services.AddTransient<SearchViewModel>();
            services.AddTransient<DownloadsViewModel>();
            services.AddTransient<FavoritesViewModel>();
            services.AddTransient<PlayHistoryViewModel>();
            services.AddTransient<PlaylistsViewModel>();
            services.AddTransient<SettingsViewModel>();
            services.AddTransient<YouTubeLinkViewModel>();

            // Register MiniPlayerViewModel as Singleton (shared across all pages)
            services.AddSingleton<MiniPlayerViewModel>();

            // Register MainWindow
            services.AddSingleton<MainWindow>();

            Services = services.BuildServiceProvider();

            // Initialize database after services are configured
            await InitializeDb();

            _window = Services.GetRequiredService<MainWindow>();
            _window.Activate();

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
    }
}

