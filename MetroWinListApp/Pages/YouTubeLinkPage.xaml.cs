using MetroWinList.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using System;
using System.ComponentModel;

namespace MetroWinList.Pages
{
    public sealed partial class YouTubeLinkPage : Page, INotifyPropertyChanged
    {
        public YouTubeLinkViewModel ViewModel { get; set; }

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

        private Visibility _isLoadingVisible = Visibility.Collapsed;
        public Visibility IsLoadingVisible
        {
            get => _isLoadingVisible;
            set
            {
                if (_isLoadingVisible != value)
                {
                    _isLoadingVisible = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLoadingVisible)));
                }
            }
        }

        private Visibility _showVideoInfo = Visibility.Collapsed;
        public Visibility ShowVideoInfo
        {
            get => _showVideoInfo;
            set
            {
                if (_showVideoInfo != value)
                {
                    _showVideoInfo = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowVideoInfo)));
                }
            }
        }

        private Visibility _showPlaylistInfo = Visibility.Collapsed;
        public Visibility ShowPlaylistInfo
        {
            get => _showPlaylistInfo;
            set
            {
                if (_showPlaylistInfo != value)
                {
                    _showPlaylistInfo = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowPlaylistInfo)));
                }
            }
        }

        public YouTubeLinkPage()
        {
           InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            
            // Try to get ViewModel from navigation parameter
            if (e.Parameter is YouTubeLinkViewModel viewModel)
            {
                ViewModel = viewModel;
                ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                DataContext = ViewModel;
                
                // Initialize visibility states
                IsLoadingVisible = ViewModel.IsLoading ? Visibility.Visible : Visibility.Collapsed;
                ShowVideoInfo = ViewModel.ContentType == "video" ? Visibility.Visible : Visibility.Collapsed;
                ShowPlaylistInfo = ViewModel.ContentType == "playlist" ? Visibility.Visible : Visibility.Collapsed;
                
                System.Diagnostics.Debug.WriteLine($"[YouTubeLinkPage] ViewModel initialized - IsLoading: {ViewModel.IsLoading}");
            }
            else if (e.Parameter is IServiceProvider serviceProvider)
            {
                var vm = serviceProvider.GetService<YouTubeLinkViewModel>();
                if (vm != null)
                {
                    ViewModel = vm;
                    ViewModel.PropertyChanged += ViewModel_PropertyChanged;
                    DataContext = ViewModel;
                    
                    // Initialize visibility states
                    IsLoadingVisible = ViewModel.IsLoading ? Visibility.Visible : Visibility.Collapsed;
                    ShowVideoInfo = ViewModel.ContentType == "video" ? Visibility.Visible : Visibility.Collapsed;
                    ShowPlaylistInfo = ViewModel.ContentType == "playlist" ? Visibility.Visible : Visibility.Collapsed;
                    
                    System.Diagnostics.Debug.WriteLine($"[YouTubeLinkPage] ViewModel initialized from ServiceProvider - IsLoading: {ViewModel.IsLoading}");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("[YouTubeLinkPage] ERROR: Failed to get ViewModel from navigation parameter");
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
                if (e.PropertyName == nameof(ViewModel.IsLoading))
                {
                    IsLoadingVisible = ViewModel.IsLoading ? Visibility.Visible : Visibility.Collapsed;
                }
                else if (e.PropertyName == nameof(ViewModel.ErrorMessage))
                {
                    HasError = !string.IsNullOrEmpty(ViewModel.ErrorMessage);
                }
                else if (e.PropertyName == nameof(ViewModel.ContentType))
                {
                    ShowVideoInfo = ViewModel.ContentType == "video" ? Visibility.Visible : Visibility.Collapsed;
                    ShowPlaylistInfo = ViewModel.ContentType == "playlist" ? Visibility.Visible : Visibility.Collapsed;

                    // Update video thumbnail if available
                    if (ShowVideoInfo == Visibility.Visible && !string.IsNullOrEmpty(ViewModel.VideoThumbnail))
                    {
                        var thumbnail = this.FindName("VideoThumbnail") as Microsoft.UI.Xaml.Controls.Image;
                        if (thumbnail != null)
                        {
                            thumbnail.Source = new BitmapImage(new Uri(ViewModel.VideoThumbnail));
                        }
                    }
                }
            });
        }

        private void UrlTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                if (!string.IsNullOrWhiteSpace(ViewModel?.Url))
                {
                    ViewModel?.LoadUrlCommand.Execute(null);
                }
                e.Handled = true;
            }
        }

        private void DownloadPlaylistButton_Click(object sender, RoutedEventArgs e)
        {
            var rangeSection = this.FindName("DownloadRangeSection") as StackPanel;
            if (rangeSection != null)
            {
                rangeSection.Visibility = rangeSection.Visibility == Visibility.Visible
                    ? Visibility.Collapsed
                    : Visibility.Visible;
            }
        }

        private async void DownloadRangeButton_Click(object sender, RoutedEventArgs e)
        {
            var startBox = this.FindName("StartIndexBox") as NumberBox;
            var endBox = this.FindName("EndIndexBox") as NumberBox;

            if (startBox == null || endBox == null)
                return;

            var startIndex = (int)startBox.Value;
            var endIndex = (int)endBox.Value;

            if (startIndex > endIndex)
            {
                var dialog = new ContentDialog
                {
                    Title = "Invalid Range",
                    Content = "Start index must be less than or equal to end index.",
                    CloseButtonText = "OK",
                    XamlRoot = this.XamlRoot
                };
                await dialog.ShowAsync();
                return;
            }

            await ViewModel.DownloadPlaylistRangeAsync(startIndex, endIndex);
            
            var rangeSection = this.FindName("DownloadRangeSection") as StackPanel;
            if (rangeSection != null)
            {
                rangeSection.Visibility = Visibility.Collapsed;
            }
        }

        private void CancelDownloadRangeButton_Click(object sender, RoutedEventArgs e)
        {
            var rangeSection = this.FindName("DownloadRangeSection") as StackPanel;
            if (rangeSection != null)
            {
                rangeSection.Visibility = Visibility.Collapsed;
            }
        }
    }
}
