using Jellyfin.Data.Enums;
using Jellyfin.Extensions;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Model.Playlists;
using MediaBrowser.Model.Tasks;

namespace ComfyTime;
public class ComfyTimeTask : IScheduledTask
{
    private readonly ILibraryManager _libraryManager;
    private readonly IUserDataManager _userDataManager;
    private readonly IUserManager _userManager;
    private readonly IPlaylistManager _playlistManager;

    public ComfyTimeTask(
        ILibraryManager libraryManager,
        IUserDataManager userDataManager,
        IUserManager userManager,
        IPlaylistManager playlistManager)
    {
        _libraryManager = libraryManager;
        _userDataManager = userDataManager;
        _userManager = userManager;
        _playlistManager = playlistManager;
    }

    // --- Task Metadata for the Jellyfin Dashboard ---
    public string Name => "Generate Comfy Time Playlist";
    public string Key => "ComfyTimeGenerator";
    public string Description => "Generates a randomized, balanced playlist of comfy TV shows.";
    public string Category => "Comfy Time";

    // Set the task to run automatically (e.g., every day at 3 AM)
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return new[]
        {
            new TaskTriggerInfo
            {
                Type = TaskTriggerInfoType.DailyTrigger,
                TimeOfDayTicks = TimeSpan.FromHours(3).Ticks
            }
        };
    }

    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        // --- 1. PULL CONFIGURATION ---
        var config = ComfyTime.Instance.Configuration;

        if (string.IsNullOrWhiteSpace(config.TargetUserId) || config.ComfyShowIds.Length == 0)
        {
            // Exit early if the user hasn't configured the plugin yet
            return;
        }

        // Convert string IDs back to GUIDs safely
        var myUserId = Guid.Parse(config.TargetUserId);
        var comfyShowIds = config.ComfyShowIds.Select(Guid.Parse).ToList();

        var user = _userManager.GetUserById(myUserId);
        if (user is null)
            return;

        progress.Report(10); // Update progress bar in UI

        // --- 2. FETCH EPISODES ---
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = new[] { BaseItemKind.Episode },
            IsVirtualItem = false,
            Recursive = true,
            // Tell Jellyfin to only return episodes that have these Series IDs anywhere in their parent tree
            AncestorIds = comfyShowIds.ToArray()
        };

        var allEpisodes = _libraryManager.GetItemList(query)
            .OfType<Episode>()
            .ToList();

        // --- 3. FILTER RECENTLY PLAYED ---
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        var eligibleEpisodes = allEpisodes.Where(ep =>
        {
            var userData = _userDataManager.GetUserData(user, ep);
            // Keep if it hasn't been played, OR if it was played more than 30 days ago
            return !userData.Played && (!userData.LastPlayedDate.HasValue || userData.LastPlayedDate.Value < thirtyDaysAgo);
        }).ToList();

        progress.Report(50);

        // --- 4. BALANCE SHOWS (Round-Robin) ---
        // Use FindSeriesId() to safely group the episodes by their respective overarching TV shows
        var episodesByShow = eligibleEpisodes.GroupBy(ep => ep.FindSeriesId()).ToList();
        var playlistQueue = new List<Episode>();
        var random = new Random();

        bool addedAny;
        do
        {
            addedAny = false;
            foreach (var showGroup in episodesByShow)
            {
                var availableEpisodes = showGroup.Where(ep => !playlistQueue.Any(pq => pq.Id == ep.Id)).ToList();
                if (availableEpisodes.Any())
                {
                    var randomEp = availableEpisodes[random.Next(availableEpisodes.Count)];
                    playlistQueue.Add(randomEp);
                    addedAny = true;
                }
            }
        } while (addedAny && playlistQueue.Count < 200); // Cap playlist size so it doesn't get massive

        // Final shuffle to randomize the order
        var finalPlaylistItems = playlistQueue.OrderBy(x => random.Next()).ToList();
        progress.Report(80);

        // --- 5. OVERWRITE PLAYLIST ---
        // Find existing playlist
        var existingPlaylist = _libraryManager.GetItemList(new InternalItemsQuery(user)
        {
            IncludeItemTypes = new[] { BaseItemKind.Playlist },
            Name = "Comfy Time"
        }).FirstOrDefault() as Playlist;

        // If it exists, delete it so we can start fresh
        if (existingPlaylist != null)
        {
            _libraryManager.DeleteItem(existingPlaylist, new DeleteOptions { DeleteFileLocation = true });
        }

        // Create the new playlist with our shuffled items
        var playlistCreationRequest = new PlaylistCreationRequest
        {
            Name = "Comfy Time",
            ItemIdList = finalPlaylistItems.Select(i => i.Id).ToArray(),
            UserId = myUserId
        };

        await _playlistManager.CreatePlaylist(playlistCreationRequest);
        progress.Report(100);
    }
}