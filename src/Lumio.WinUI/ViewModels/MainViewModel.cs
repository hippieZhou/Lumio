// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Lumio.Application.Messages;
using Lumio.WinUI.Contracts.ViewModels;
using Lumio.WinUI.Helpers;
using Lumio.WinUI.Models;
using Lumio.WinUI.ViewModels.ControlViewModels;

namespace Lumio.WinUI.ViewModels;

/// <summary>
/// Coordinator ViewModel for Lumio's Active Theater <c>MainPage</c>.
/// Composes <see cref="ChannelDrawerViewModel"/>, <see cref="PlaybackControlViewModel"/>,
/// and <see cref="TheaterChromeViewModel"/> to keep each module focused and maintainable.
/// </summary>
public sealed partial class MainViewModel : ViewModelBase
{
    private readonly IMessenger? _messenger;
    private bool _isInitialized;

    public MainViewModel(
        ChannelDrawerViewModel drawer,
        PlaybackControlViewModel playback,
        TheaterChromeViewModel chrome,
        IMessenger messenger)
    {
        Drawer = drawer;
        Playback = playback;
        Chrome = chrome;
        _messenger = messenger;

        Drawer.ChannelSelectionRequested += OnChannelSelectionRequestedAsync;
        Drawer.SourceChannelsLoaded += OnSourceChannelsLoadedAsync;
        Drawer.ChannelLatencyUpdated += OnChannelLatencyUpdated;
        Drawer.OpenSettingsRequested += OnOpenSettingsRequested;

        _messenger.Register<MainViewModel, DataChangedMessage>(this, static (recipient, message) =>
        {
            _ = message;
            _ = recipient.Drawer.ReloadSourcesAndChannelsAsync();
        });
    }

    public ChannelDrawerViewModel Drawer { get; }

    public PlaybackControlViewModel Playback { get; }

    public TheaterChromeViewModel Chrome { get; }

    public async Task InitializeAsync()
    {
        if (_isInitialized)
        {
            return;
        }

        _isInitialized = true;

        await Playback.RestoreSavedVolumeAsync().ConfigureAwait(false);
        await Drawer.ReloadSourcesAndChannelsAsync().ConfigureAwait(false);
        await Playback.PlayCurrentChannelIfAvailableAsync().ConfigureAwait(false);
    }

    public void Detach()
    {
        Drawer.ChannelSelectionRequested -= OnChannelSelectionRequestedAsync;
        Drawer.SourceChannelsLoaded -= OnSourceChannelsLoadedAsync;
        Drawer.ChannelLatencyUpdated -= OnChannelLatencyUpdated;
        Drawer.OpenSettingsRequested -= OnOpenSettingsRequested;

        Drawer.Detach();
        Playback.Detach();
        Chrome.Detach();
        _messenger?.UnregisterAll(this);
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task SelectChannelAsync(ChannelItemViewModel? channel)
    {
        if (channel is null)
        {
            return;
        }

        if (Playback.CurrentChannel?.Id == channel.Id &&
            !Playback.HasPlaybackError &&
            (Playback.IsPlaying || Playback.IsBuffering))
        {
            return;
        }

        Drawer.MarkChannelPlaying(channel);
        var recordedPreviousId = await Playback.PlayChannelAsync(channel);
        if (recordedPreviousId.HasValue)
        {
            Drawer.RecordRecentChannel(recordedPreviousId.Value);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PreviousChannelAsync()
    {
        var target = Drawer.GetAdjacentChannel(Playback.CurrentChannel, -1);
        if (target is not null)
        {
            await SelectChannelAsync(target);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task NextChannelAsync()
    {
        var target = Drawer.GetAdjacentChannel(Playback.CurrentChannel, 1);
        if (target is not null)
        {
            await SelectChannelAsync(target);
        }
    }

    private Task OnChannelSelectionRequestedAsync(ChannelItemViewModel channel)
        => SelectChannelAsync(channel);

    private async Task OnSourceChannelsLoadedAsync(ChannelItemViewModel? activeChannel, bool autoPlayIfChanged)
    {
        var previousUrl = Playback.CurrentChannel?.StreamUrl;

        await UIHelper.ExecuteOnUIThreadAsync(() =>
        {
            Playback.ApplyActiveChannelSnapshot(activeChannel);
        }).ConfigureAwait(false);

        if (activeChannel is null)
        {
            await Playback.StopAsync().ConfigureAwait(false);
            return;
        }

        if (autoPlayIfChanged &&
            !string.Equals(previousUrl, activeChannel.StreamUrl, StringComparison.Ordinal))
        {
            await Playback.PlayCurrentChannelIfAvailableAsync().ConfigureAwait(false);
        }
    }

    private void OnChannelLatencyUpdated(Guid channelId, int latencyMs)
    {
        Playback.UpdateActiveChannelLatency(channelId, latencyMs);
    }

    private void OnOpenSettingsRequested()
    {
        _ = Chrome.ToggleSettingsCommand.ExecuteAsync(null);
    }
}
