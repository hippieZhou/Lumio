// Copyright (c) hippieZhou. All rights reserved.

using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI;
using Lumio.Application.Contracts.Services;
using Lumio.Application.Models;
using Lumio.WinUI.Contracts.Services.Settings;
using Lumio.WinUI.Contracts.ViewModels;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Microsoft.UI.Dispatching;

namespace Lumio.WinUI.ViewModels.ControlViewModels;

/// <summary>
/// Manages the left-docked channel drawer: subscription source selection, off-thread channel
/// loading and filtering, dynamic category chips, favorites, and throttled batch latency probing.
/// </summary>
public sealed partial class ChannelDrawerViewModel : ViewModelBase
{
    private readonly IPlaylistService? _playlistService;
    private readonly ISubscriptionSourceService? _subscriptionSourceService;
    private readonly IActiveSourceSettings? _activeSourceSettings;
    private readonly ILastPlayedChannelSettings? _lastPlayedChannelSettings;
    private readonly IPlaybackEngineService? _playbackEngineService;
    private readonly IChannelLatencyService? _channelLatencyService;
    private readonly List<ChannelItemViewModel> _allChannels = [];
    private readonly List<Guid> _recentChannelIds = [];
    private CancellationTokenSource? _latencyProbeCts;
    private CancellationTokenSource? _filterCts;
    private CancellationTokenSource? _sourceLoadCts;
    private bool _isSuppressingSourceSelection;

    public ChannelDrawerViewModel(
        IPlaylistService playlistService,
        ISubscriptionSourceService subscriptionSourceService,
        IActiveSourceSettings activeSourceSettings,
        ILastPlayedChannelSettings lastPlayedChannelSettings,
        IPlaybackEngineService playbackEngineService,
        IChannelLatencyService channelLatencyService)
    {
        _playlistService = playlistService;
        _subscriptionSourceService = subscriptionSourceService;
        _activeSourceSettings = activeSourceSettings;
        _lastPlayedChannelSettings = lastPlayedChannelSettings;
        _playbackEngineService = playbackEngineService;
        _channelLatencyService = channelLatencyService;
    }

    public event Func<ChannelItemViewModel, Task>? ChannelSelectionRequested;

    public event Func<ChannelItemViewModel?, bool, Task>? SourceChannelsLoaded;

    public event Action<Guid, int>? ChannelLatencyUpdated;

    public event Action? OpenSettingsRequested;

    public ObservableCollection<SubscriptionSourceItem> SubscriptionSources { get; } = [];

    public ObservableCollection<CategoryChipItem> CategoryChips { get; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ChannelItemViewModel> FilteredChannels { get; set; } = [];

    [ObservableProperty]
    public partial SubscriptionSourceItem? SelectedSubscriptionSource { get; set; }

    partial void OnSelectedSubscriptionSourceChanged(SubscriptionSourceItem? value)
    {
        if (_isSuppressingSourceSelection)
        {
            return;
        }

        if (_activeSourceSettings is not null)
        {
            _ = _activeSourceSettings.SetActiveSourceIdAsync(value?.Id);
        }

        _ = LoadChannelsForSourceAsync(value?.Id, autoPlayIfChanged: true);
    }

    [ObservableProperty]
    public partial ChannelItemViewModel? ActiveChannel { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChannelListState))]
    public partial bool HasChannels { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ChannelListState))]
    public partial bool IsLoadingChannels { get; set; }

    public string ChannelListState => IsLoadingChannels
        ? "Loading"
        : HasChannels
            ? "Ready"
            : "Empty";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmptyStateTitle))]
    [NotifyPropertyChangedFor(nameof(EmptyStateDescription))]
    [NotifyPropertyChangedFor(nameof(HasSources))]
    public partial int SourceCount { get; set; }

    public bool HasSources => SourceCount > 0;

    public string EmptyStateTitle => HasSources
        ? "Drawer_EmptyNoMatchTitle".GetLocalized()
        : "Drawer_EmptyNoSourcesTitle".GetLocalized();

    public string EmptyStateDescription => HasSources
        ? "Drawer_EmptyNoMatchDescription".GetLocalized()
        : "Drawer_EmptyNoSourcesDescription".GetLocalized();

    [ObservableProperty]
    public partial string SelectedCategoryKey { get; set; } = "all";

    [ObservableProperty]
    public partial string SearchQuery { get; set; } = string.Empty;

    partial void OnSearchQueryChanged(string value)
    {
        _ = ApplyFilterAsync(debounceMs: 120);
    }

    [ObservableProperty]
    public partial string StatusSummaryText { get; set; } = "0 频道";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRefreshLatency))]
    public partial bool IsProbingLatency { get; set; }

    public bool CanRefreshLatency => !IsProbingLatency && HasChannels;

    public async Task ReloadSourcesAndChannelsAsync()
    {
        if (_subscriptionSourceService is null || _playlistService is null)
        {
            return;
        }

        try
        {
            var sources = await _subscriptionSourceService.GetSourcesAsync().ConfigureAwait(false);
            var preferredId = SelectedSubscriptionSource?.Id ?? _activeSourceSettings?.ActiveSourceId;

            Guid? selectedSourceId = null;

            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                _isSuppressingSourceSelection = true;
                try
                {
                    SubscriptionSources.Clear();
                    foreach (var dto in sources)
                    {
                        SubscriptionSources.Add(SubscriptionSourceItem.FromDto(dto));
                    }

                    SourceCount = SubscriptionSources.Count;

                    var target = SubscriptionSources.FirstOrDefault(s => s.Id == preferredId)
                        ?? SubscriptionSources.FirstOrDefault();

                    SelectedSubscriptionSource = target;
                    selectedSourceId = target?.Id;
                }
                finally
                {
                    _isSuppressingSourceSelection = false;
                }
            }).ConfigureAwait(false);

            await LoadChannelsForSourceAsync(selectedSourceId).ConfigureAwait(false);
        }
        catch
        {
            // Keep current state if database query fails.
        }
    }

    public void SetCategory(string categoryKey)
    {
        if (string.Equals(SelectedCategoryKey, categoryKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SelectedCategoryKey = categoryKey;
        foreach (var chip in CategoryChips)
        {
            chip.IsSelected = string.Equals(chip.Key, categoryKey, StringComparison.OrdinalIgnoreCase);
        }

        _ = ApplyFilterAsync(debounceMs: 0);
    }

    public void MarkChannelPlaying(ChannelItemViewModel? channel)
    {
        foreach (var item in _allChannels)
        {
            item.IsPlaying = channel is not null && item.Id == channel.Id;
        }

        ActiveChannel = channel;
    }

    public void RecordRecentChannel(Guid channelId)
    {
        _recentChannelIds.Remove(channelId);
        _recentChannelIds.Insert(0, channelId);
        RebuildCategoryChips();
    }

    public ChannelItemViewModel? GetAdjacentChannel(ChannelItemViewModel? current, int delta)
    {
        if (FilteredChannels.Count == 0)
        {
            return null;
        }

        if (delta < 0)
        {
            var currentIndex = current is null ? 0 : IndexOfChannel(FilteredChannels, current);
            var nextIndex = currentIndex <= 0 ? FilteredChannels.Count - 1 : currentIndex - 1;
            return FilteredChannels[nextIndex];
        }
        else
        {
            var currentIndex = current is null ? -1 : IndexOfChannel(FilteredChannels, current);
            var nextIndex = (currentIndex + 1) % FilteredChannels.Count;
            return FilteredChannels[nextIndex];
        }
    }

    public void Detach()
    {
        CancelSourceLoad();
        CancelFilter();
        CancelLatencyProbe();
    }

    [RelayCommand]
    private Task RefreshLatencyAsync()
    {
        StartLatencyProbe(forceRefresh: true);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void OpenSettings()
    {
        OpenSettingsRequested?.Invoke();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectChannelAsync(ChannelItemViewModel? channel)
    {
        if (channel is null || ChannelSelectionRequested is null)
        {
            return;
        }

        await ChannelSelectionRequested.Invoke(channel);
    }

    [RelayCommand]
    private async Task ToggleFavoriteAsync(ChannelItemViewModel? channel)
    {
        if (channel is null)
        {
            return;
        }

        channel.IsFavorite = !channel.IsFavorite;
        if (_playlistService is not null)
        {
            await _playlistService.ToggleFavoriteAsync(channel.Id);
        }

        if (string.Equals(SelectedCategoryKey, "favorites", StringComparison.OrdinalIgnoreCase))
        {
            _ = ApplyFilterAsync(debounceMs: 0);
        }
    }

    private async Task LoadChannelsForSourceAsync(Guid? subscriptionSourceId, bool autoPlayIfChanged = false)
    {
        if (_playlistService is null)
        {
            return;
        }

        CancelSourceLoad();

        var cts = new CancellationTokenSource();
        _sourceLoadCts = cts;
        var token = cts.Token;

        try
        {
            if (!subscriptionSourceId.HasValue)
            {
                await UIHelper.ExecuteOnUIThreadAsync(() =>
                {
                    IsLoadingChannels = false;
                    ApplyBuiltChannelsOnUIThread([], null);
                }).ConfigureAwait(false);

                if (SourceChannelsLoaded is not null)
                {
                    await SourceChannelsLoaded.Invoke(null, autoPlayIfChanged).ConfigureAwait(false);
                }

                return;
            }

            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                if (!token.IsCancellationRequested)
                {
                    IsLoadingChannels = true;
                }
            }).ConfigureAwait(false);

            var previousId = ActiveChannel?.Id ?? _lastPlayedChannelSettings?.LastChannelId;
            var snapshots = await _playlistService
                .GetChannelsAsync(subscriptionSourceId.Value, token)
                .ConfigureAwait(false);
            var recentIds = await _playlistService
                .GetRecentChannelIdsAsync(cancellationToken: token)
                .ConfigureAwait(false);

            // Construct all ChannelItemViewModel objects off the UI thread to respect the 50ms UI responsiveness rule.
            var builtItems = await Task.Run(
                () =>
                {
                    token.ThrowIfCancellationRequested();
                    return BuildChannelItemsOffThread(snapshots, previousId);
                },
                token).ConfigureAwait(false);

            if (token.IsCancellationRequested)
            {
                return;
            }

            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                _recentChannelIds.Clear();
                _recentChannelIds.AddRange(recentIds);
                ApplyBuiltChannelsOnUIThread(builtItems.Items, builtItems.Active);
                IsLoadingChannels = false;
            }).ConfigureAwait(false);

            if (!token.IsCancellationRequested && SourceChannelsLoaded is not null)
            {
                await SourceChannelsLoaded.Invoke(builtItems.Active, autoPlayIfChanged).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer subscription source switch.
        }
        catch
        {
            // Keep current channel list if load fails.
        }
        finally
        {
            if (ReferenceEquals(_sourceLoadCts, cts))
            {
                _sourceLoadCts = null;
                if (IsLoadingChannels)
                {
                    _ = UIHelper.ExecuteOnUIThreadAsync(() => IsLoadingChannels = false);
                }
            }

            cts.Dispose();
        }
    }

    private (List<ChannelItemViewModel> Items, ChannelItemViewModel? Active) BuildChannelItemsOffThread(
        IReadOnlyList<ChannelSnapshotDto> snapshots,
        Guid? previousId)
    {
        var items = new List<ChannelItemViewModel>(snapshots.Count);
        foreach (var dto in snapshots)
        {
            var cachedLatency = 0;
            if (_channelLatencyService is not null)
            {
                _ = _channelLatencyService.TryGetCachedLatency(dto.StreamUrl, out cachedLatency);
            }
            else
            {
                cachedLatency = dto.LatencyMs;
            }

            items.Add(new ChannelItemViewModel
            {
                Id = dto.Id,
                Name = dto.Name,
                ShortCode = dto.ShortCode,
                BadgeColorHex = dto.BadgeColorHex,
                LogoUrl = dto.LogoUrl,
                GroupKey = dto.GroupKey,
                GroupName = dto.GroupName,
                StreamUrl = dto.StreamUrl,
                Lines = dto.Lines.Select(l => new StreamLineOption(l.Name, l.StreamUrl, cachedLatency, l.QualityLabel)).ToList(),
                Resolution = dto.Resolution,
                Fps = dto.Fps,
                LatencyMs = cachedLatency,
                IsFavorite = dto.IsFavorite,
                Is4KHdr = dto.Is4KHdr,
                CurrentProgramTitle = dto.CurrentProgramTitle,
                CurrentProgramProgress = dto.CurrentProgramProgress,
            });
        }

        var active = items.FirstOrDefault(c => c.Id == previousId) ?? items.FirstOrDefault();
        if (active is not null)
        {
            foreach (var item in items)
            {
                item.IsPlaying = item.Id == active.Id;
            }
        }

        return (items, active);
    }

    private void ApplyBuiltChannelsOnUIThread(
        List<ChannelItemViewModel> items,
        ChannelItemViewModel? active)
    {
        _allChannels.Clear();
        _allChannels.AddRange(items);

        ActiveChannel = active;
        RebuildCategoryChips();
        _ = ApplyFilterAsync(debounceMs: 0);

        StatusSummaryText = string.Format(CultureInfo.CurrentCulture, "Drawer_StatusCountFormat".GetLocalized(), _allChannels.Count);
    }

    private void RebuildCategoryChips()
    {
        var chips = new List<CategoryChipItem>
        {
            new("all", "Category_All".GetLocalized()),
        };

        var allIds = _allChannels.Select(c => c.Id).ToHashSet();
        if (_recentChannelIds.Any(allIds.Contains))
        {
            chips.Add(new("recent", "Category_Recent".GetLocalized()));
        }

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "all", "recent", "favorites", "uhd" };
        foreach (var ch in _allChannels)
        {
            if (string.IsNullOrWhiteSpace(ch.GroupKey) || string.IsNullOrWhiteSpace(ch.GroupName))
            {
                continue;
            }

            if (seenKeys.Add(ch.GroupKey))
            {
                chips.Add(new(ch.GroupKey, GetLocalizedGroupLabel(ch.GroupKey, ch.GroupName)));
            }
        }

        if (_allChannels.Any(c => c.Is4KHdr))
        {
            chips.Add(new("uhd", "Category_Uhd".GetLocalized()));
        }

        chips.Add(new("favorites", "Category_Favorites".GetLocalized()));

        if (!chips.Any(c => string.Equals(c.Key, SelectedCategoryKey, StringComparison.OrdinalIgnoreCase)))
        {
            SelectedCategoryKey = "all";
        }

        CategoryChips.Clear();
        foreach (var chip in chips)
        {
            chip.IsSelected = string.Equals(chip.Key, SelectedCategoryKey, StringComparison.OrdinalIgnoreCase);
            CategoryChips.Add(chip);
        }
    }

    private static string GetLocalizedGroupLabel(string groupKey, string fallbackName) => groupKey.ToLowerInvariant() switch
    {
        "cctv" => "Category_Cctv".GetLocalized(),
        "satellite" => "Category_Satellite".GetLocalized(),
        "sports" => "Category_Sports".GetLocalized(),
        "movies" => "Category_Movies".GetLocalized(),
        "news" => "Category_News".GetLocalized(),
        "documentary" => "Category_Documentary".GetLocalized(),
        "kids" => "Category_Kids".GetLocalized(),
        "music" => "Category_Music".GetLocalized(),
        "other" => "Category_Other".GetLocalized(),
        _ => fallbackName,
    };

    private async Task ApplyFilterAsync(int debounceMs)
    {
        CancelFilter();

        var cts = new CancellationTokenSource();
        _filterCts = cts;
        var token = cts.Token;

        var categoryKey = SelectedCategoryKey;
        var query = SearchQuery?.Trim() ?? string.Empty;
        var allSnapshot = _allChannels.ToList();
        var recentSnapshot = _recentChannelIds.ToList();

        try
        {
            if (debounceMs > 0)
            {
                await Task.Delay(debounceMs, token).ConfigureAwait(false);
            }

            // Perform filtering completely off the UI thread so chip clicks stay 100% responsive.
            var nextList = await Task.Run(() =>
            {
                token.ThrowIfCancellationRequested();

                IEnumerable<ChannelItemViewModel> matched;
                if (string.Equals(categoryKey, "recent", StringComparison.OrdinalIgnoreCase))
                {
                    var byId = allSnapshot.ToDictionary(c => c.Id);
                    matched = recentSnapshot
                        .Where(byId.ContainsKey)
                        .Select(id => byId[id]);
                }
                else
                {
                    matched = allSnapshot.Where(ch => categoryKey switch
                    {
                        "all" => true,
                        "uhd" => ch.Is4KHdr || string.Equals(ch.GroupKey, "uhd", StringComparison.OrdinalIgnoreCase),
                        "favorites" => ch.IsFavorite,
                        _ => string.Equals(ch.GroupKey, categoryKey, StringComparison.OrdinalIgnoreCase),
                    });
                }

                if (!string.IsNullOrEmpty(query))
                {
                    matched = matched.Where(ch =>
                        ch.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        ch.CurrentProgramTitle.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        ch.GroupName.Contains(query, StringComparison.OrdinalIgnoreCase));
                }

                return matched.ToList();
            }, token).ConfigureAwait(false);

            if (token.IsCancellationRequested)
            {
                return;
            }

            // Single atomic swap on UI thread: ListView is virtualized and only realizes visible items.
            await UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                FilteredChannels = nextList;
                HasChannels = nextList.Count > 0;
                OnPropertyChanged(nameof(CanRefreshLatency));

                if (_channelLatencyService is not null && nextList.Count > 0)
                {
                    StartLatencyProbe(forceRefresh: false);
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer category click or search keystroke.
        }
        finally
        {
            if (ReferenceEquals(_filterCts, cts))
            {
                _filterCts = null;
            }

            cts.Dispose();
        }
    }

    private void StartLatencyProbe(bool forceRefresh)
    {
        if (_channelLatencyService is null || FilteredChannels.Count == 0)
        {
            return;
        }

        CancelLatencyProbe();

        var targets = FilteredChannels;
        var cts = new CancellationTokenSource();
        _latencyProbeCts = cts;
        var token = cts.Token;

        if (forceRefresh)
        {
            foreach (var ch in targets)
            {
                ch.LatencyMs = 0;
            }
        }

        var userAgent = _playbackEngineService?.CurrentOptions.CustomUserAgent;
        var pendingResults = new ConcurrentQueue<ChannelLatencyProbeResult>();
        var flushScheduled = 0;

        _ = Task.Run(async () =>
        {
            // Build probe map off the UI thread so large playlists never stall the UI thread.
            var urlMap = new Dictionary<string, List<ChannelItemViewModel>>(StringComparer.Ordinal);
            var cachedToApply = new List<(ChannelItemViewModel Channel, int LatencyMs)>();

            foreach (var ch in targets)
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                if (string.IsNullOrWhiteSpace(ch.StreamUrl))
                {
                    continue;
                }

                if (!forceRefresh)
                {
                    if (ch.LatencyMs != 0)
                    {
                        continue;
                    }

                    if (_channelLatencyService.TryGetCachedLatency(ch.StreamUrl, out var cachedMs) && cachedMs != 0)
                    {
                        cachedToApply.Add((ch, cachedMs));
                        continue;
                    }
                }

                if (!urlMap.TryGetValue(ch.StreamUrl, out var list))
                {
                    list = [];
                    urlMap[ch.StreamUrl] = list;
                }

                list.Add(ch);
            }

            if (cachedToApply.Count > 0 && !token.IsCancellationRequested)
            {
                await UIHelper.ExecuteOnUIThreadAsync(() =>
                {
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    foreach (var (ch, cachedMs) in cachedToApply)
                    {
                        ch.LatencyMs = cachedMs;
                    }
                }, DispatcherQueuePriority.Low).ConfigureAwait(false);
            }

            if (urlMap.Count == 0)
            {
                _ = UIHelper.ExecuteOnUIThreadAsync(() =>
                {
                    if (ReferenceEquals(_latencyProbeCts, cts))
                    {
                        IsProbingLatency = false;
                        _latencyProbeCts = null;
                    }
                }, DispatcherQueuePriority.Low);
                cts.Dispose();
                return;
            }

            _ = UIHelper.ExecuteOnUIThreadAsync(() =>
            {
                if (!token.IsCancellationRequested && ReferenceEquals(_latencyProbeCts, cts))
                {
                    IsProbingLatency = true;
                }
            }, DispatcherQueuePriority.Low);

            void FlushResultsToUI()
            {
                _ = UIHelper.ExecuteOnUIThreadAsync(() =>
                {
                    Interlocked.Exchange(ref flushScheduled, 0);
                    if (token.IsCancellationRequested)
                    {
                        return;
                    }

                    while (pendingResults.TryDequeue(out var result))
                    {
                        if (!urlMap.TryGetValue(result.StreamUrl, out var channels))
                        {
                            continue;
                        }

                        foreach (var ch in channels)
                        {
                            ch.LatencyMs = result.LatencyMs;
                            ChannelLatencyUpdated?.Invoke(ch.Id, result.LatencyMs);
                        }
                    }
                }, DispatcherQueuePriority.Low);
            }

            try
            {
                await _channelLatencyService.ProbeBatchAsync(
                    urlMap.Keys,
                    result =>
                    {
                        if (token.IsCancellationRequested)
                        {
                            return;
                        }

                        pendingResults.Enqueue(result);
                        if (Interlocked.CompareExchange(ref flushScheduled, 1, 0) == 0)
                        {
                            _ = Task.Delay(120, token).ContinueWith(
                                _ => FlushResultsToUI(),
                                CancellationToken.None,
                                TaskContinuationOptions.NotOnCanceled,
                                TaskScheduler.Default);
                        }
                    },
                    userAgent: userAgent,
                    forceRefresh: forceRefresh,
                    maxConcurrency: 8,
                    cancellationToken: token).ConfigureAwait(false);

                if (!pendingResults.IsEmpty && !token.IsCancellationRequested)
                {
                    FlushResultsToUI();
                }
            }
            catch (OperationCanceledException)
            {
                // Superseded by newer probe or page unload.
            }
            finally
            {
                _ = UIHelper.ExecuteOnUIThreadAsync(() =>
                {
                    if (ReferenceEquals(_latencyProbeCts, cts))
                    {
                        IsProbingLatency = false;
                        _latencyProbeCts = null;
                    }
                });
                cts.Dispose();
            }
        }, CancellationToken.None);
    }

    private void CancelSourceLoad()
    {
        var previous = _sourceLoadCts;
        _sourceLoadCts = null;
        if (previous is null)
        {
            return;
        }

        try
        {
            previous.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }
    }

    private void CancelFilter()
    {
        var previous = _filterCts;
        _filterCts = null;
        if (previous is null)
        {
            return;
        }

        try
        {
            previous.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }
    }

    private void CancelLatencyProbe()
    {
        var previous = _latencyProbeCts;
        _latencyProbeCts = null;
        if (previous is null)
        {
            return;
        }

        try
        {
            previous.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already disposed.
        }
    }

    private static int IndexOfChannel(IReadOnlyList<ChannelItemViewModel> list, ChannelItemViewModel target)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Id == target.Id)
            {
                return i;
            }
        }

        return -1;
    }
}
