using MetroWinList.ViewModels;
using MetroWinList.Services.DbServices;
using MetroWinList.Services.AppServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace MetroWinList.Pages
{
    public sealed partial class DownloadsPage : Page, INotifyPropertyChanged
    {
        public DownloadsViewModel ViewModel { get; set; } = null!;

        public event PropertyChangedEventHandler? PropertyChanged;

        private bool _hasError;
        public bool HasError
        {
            get => _hasError;
            set
            {
                if (_hasError != value)
                {
                    _hasError = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasError)));
                }
            }
        }

        private bool _showNoDownloads;
        public bool ShowNoDownloads
        {
            get => _showNoDownloads;
            set
            {
                if (_showNoDownloads != value)
                {
                    _showNoDownloads = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowNoDownloads)));
                }
            }
        }

        private bool _hasDownloads;
        public bool HasDownloads
        {
            get => _hasDownloads;
            set
            {
                if (_hasDownloads != value)
                {
                    _hasDownloads = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasDownloads)));
                }
            }
        }

        public DownloadsPage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is DownloadsViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;

                _ = ViewModel.LoadDownloadsCommand.ExecuteAsync(null);
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            if (ViewModel != null)
            {
                ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
            }
        }

        private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                if (e.PropertyName == nameof(ViewModel.ErrorMessage))
                {
                    HasError = !string.IsNullOrEmpty(ViewModel.ErrorMessage);
                }
                else if (e.PropertyName == nameof(ViewModel.TotalDownloads))
                {
                    ShowNoDownloads = ViewModel.TotalDownloads == 0 && !ViewModel.IsLoading;
                    HasDownloads = ViewModel.TotalDownloads > 0;
                }
                else if (e.PropertyName == nameof(ViewModel.IsLoading))
                {
                    ShowNoDownloads = ViewModel.TotalDownloads == 0 && !ViewModel.IsLoading;
                }
            });
        }

        private async void PlayButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is DownloadedSongViewModel download)
            {
                await ViewModel.PlaySongCommand.ExecuteAsync(download);
            }
        }

        private async void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is DownloadedSongViewModel download)
            {
                var dialog = new ContentDialog
                {
                    XamlRoot = this.XamlRoot,
                    Title = "Delete Download",
                    Content = CreateDeleteDialogContent(download),
                    PrimaryButtonText = "Delete from DB only",
                    SecondaryButtonText = "Delete DB + File",
                    CloseButtonText = "Cancel",
                    DefaultButton = ContentDialogButton.Close
                };

                var result = await dialog.ShowAsync();

                if (result == ContentDialogResult.Primary)
                {
                    // Delete from DB only
                    await ViewModel.DeleteDownloadCommand.ExecuteAsync(download);
                }
                else if (result == ContentDialogResult.Secondary)
                {
                    // Delete from DB and file
                    await DeleteDownloadWithFile(download);
                }
            }
        }

        private StackPanel CreateDeleteDialogContent(DownloadedSongViewModel download)
        {
            var panel = new StackPanel { Spacing = 12 };
            
            panel.Children.Add(new TextBlock
            {
                Text = $"Are you sure you want to delete '{download.SongTitle}'?",
                TextWrapping = TextWrapping.Wrap
            });

            panel.Children.Add(new TextBlock
            {
                Text = "Choose how to delete:",
                TextWrapping = TextWrapping.Wrap,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Margin = new Thickness(0, 8, 0, 0)
            });

            panel.Children.Add(new TextBlock
            {
                Text = "• Delete from DB only: Removes from the list but keeps the downloaded file",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
            });

            panel.Children.Add(new TextBlock
            {
                Text = "• Delete DB + File: Removes from the list and deletes the downloaded file",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
            });

            return panel;
        }

        private async System.Threading.Tasks.Task DeleteDownloadWithFile(DownloadedSongViewModel download)
        {
            try
            {
                // Get the file path from Python's download directory
                var downloadsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Music",
                    "MetroWinList"
                );

                // Try to find and delete the file
                var files = Directory.GetFiles(downloadsPath, "*.mp3", SearchOption.TopDirectoryOnly)
                    .Concat(Directory.GetFiles(downloadsPath, "*.mp4", SearchOption.TopDirectoryOnly));

                foreach (var file in files)
                {
                    if (Path.GetFileNameWithoutExtension(file).Contains(download.VideoId) ||
                        Path.GetFileNameWithoutExtension(file).Contains(download.SongTitle))
                    {
                        File.Delete(file);
                        break;
                    }
                }

                // Delete from database
                await ViewModel.DeleteDownloadCommand.ExecuteAsync(download);
            }
            catch (Exception ex)
            {
                ViewModel.ErrorMessage = $"Failed to delete file: {ex.Message}";
            }
        }

        private async void RetryButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is DownloadedSongViewModel download)
            {
                var song = await App.Services.GetRequiredService<IDbSongsService>().GetSongByIdAsync(download.SongId);
                if (song == null) return;

                download.Status = MetroWinListDb.Enums.Enums.DownloadStatus.Downloading;
                download.Progress = 0;
                
                var downloadsService = App.Services.GetRequiredService<IDbDownloadsService>();
                var pythonWorker = App.Services.GetRequiredService<PythonWorkerService>();
                
                await downloadsService.UpdateDownloadStatusAsync(download.VideoId, MetroWinListDb.Enums.Enums.DownloadStatus.Downloading);
                await pythonWorker.DownloadAsync(download.VideoId);
            }
        }
    }
}
