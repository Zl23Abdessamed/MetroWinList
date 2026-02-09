using MetroWinList.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace MetroWinList.Pages
{
    public sealed partial class HomePage : Page
    {
        public HomeViewModel ViewModel { get; set; }

        public HomePage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is HomeViewModel viewModel)
            {
                ViewModel = viewModel;
                DataContext = ViewModel;

                ViewModel.LoadDataCommand.Execute(null);
            }
        }
    }

    public partial class HomeViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        private int _totalSongs;
        public int TotalSongs
        {
            get => _totalSongs;
            set
            {
                if (_totalSongs != value)
                {
                    _totalSongs = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalSongs)));
                }
            }
        }

        private int _totalFavorites;
        public int TotalFavorites
        {
            get => _totalFavorites;
            set
            {
                if (_totalFavorites != value)
                {
                    _totalFavorites = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalFavorites)));
                }
            }
        }

        private int _totalPlaylists;
        public int TotalPlaylists
        {
            get => _totalPlaylists;
            set
            {
                if (_totalPlaylists != value)
                {
                    _totalPlaylists = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalPlaylists)));
                }
            }
        }

        private int _totalDownloads;
        public int TotalDownloads
        {
            get => _totalDownloads;
            set
            {
                if (_totalDownloads != value)
                {
                    _totalDownloads = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalDownloads)));
                }
            }
        }

        private ObservableCollection<RecentSongViewModel> _recentlyPlayed = new();
        public ObservableCollection<RecentSongViewModel> RecentlyPlayed
        {
            get => _recentlyPlayed;
            set
            {
                if (_recentlyPlayed != value)
                {
                    _recentlyPlayed = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RecentlyPlayed)));
                }
            }
        }

        public IRelayCommand LoadDataCommand { get; }
        public IRelayCommand NavigateToSearchCommand { get; }
        public IRelayCommand NavigateToPlaylistsCommand { get; }
        public IRelayCommand NavigateToFavoritesCommand { get; }

        public HomeViewModel(
            IRelayCommand loadDataCommand,
            IRelayCommand navigateToSearchCommand,
            IRelayCommand navigateToPlaylistsCommand,
            IRelayCommand navigateToFavoritesCommand)
        {
            LoadDataCommand = loadDataCommand;
            NavigateToSearchCommand = navigateToSearchCommand;
            NavigateToPlaylistsCommand = navigateToPlaylistsCommand;
            NavigateToFavoritesCommand = navigateToFavoritesCommand;
        }
    }

    public class RecentSongViewModel
    {
        public string Title { get; set; } = string.Empty;
        public string Artist { get; set; } = string.Empty;
        public string ThumbnailUrl { get; set; } = string.Empty;
    }
}
