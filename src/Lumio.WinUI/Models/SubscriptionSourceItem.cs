// Copyright (c) hippieZhou. All rights reserved.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI;
using Lumio.Application.Models;

namespace Lumio.WinUI.Models;

/// <summary>
/// Observable subscription source item displayed inside SettingsDialog and ChannelDrawerControl.
/// </summary>
public sealed partial class SubscriptionSourceItem : ObservableObject
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public bool IsLocalFile { get; init; }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardDescription))]
    public partial string SourceUri { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardDescription))]
    public partial int ChannelCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CardDescription))]
    public partial DateTimeOffset? LastSyncedAt { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSync))]
    public partial bool IsSyncing { get; set; }

    public bool CanSync => !IsSyncing;

    public string CardDescription
    {
        get
        {
            var syncTime = LastSyncedAt.HasValue
                ? LastSyncedAt.Value.ToLocalTime().ToString("MM-dd HH:mm", CultureInfo.CurrentCulture)
                : "--";
            var formatKey = IsLocalFile
                ? "Settings_SourceCardLocalDescFormat"
                : "Settings_SourceCardRemoteDescFormat";
            var summary = string.Format(CultureInfo.CurrentCulture, formatKey.GetLocalized(), ChannelCount, syncTime);

            return IsLocalFile || string.IsNullOrWhiteSpace(SourceUri)
                ? summary
                : $"{summary}\n{SourceUri}";
        }
    }

    public void ApplyDto(SubscriptionSourceDto dto)
    {
        Name = dto.Name;
        SourceUri = dto.SourceUri;
        ChannelCount = dto.ChannelCount;
        LastSyncedAt = dto.LastSyncedAt;
    }

    public static SubscriptionSourceItem FromDto(SubscriptionSourceDto dto) => new()
    {
        Id = dto.Id,
        Name = dto.Name,
        SourceUri = dto.SourceUri,
        IsLocalFile = dto.IsLocalFile,
        ChannelCount = dto.ChannelCount,
        LastSyncedAt = dto.LastSyncedAt,
    };
}
