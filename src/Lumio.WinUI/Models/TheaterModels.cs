// Copyright (c) hippieZhou. All rights reserved.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.WinUI;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace Lumio.WinUI.Models;

/// <summary>
/// Broadcast from MainViewModel to ShellViewModel to update the dynamic TitleBar playback summary.
/// </summary>
public sealed record TheaterHeaderStatusMessage(string TitleText);

/// <summary>
/// Broadcast from MainPage when 3-second inactivity auto-hide toggles floating chrome visibility.
/// </summary>
public sealed record TheaterChromeVisibilityMessage(bool IsVisible);

/// <summary>
/// Dynamic category filter chip displayed in the channel drawer header.
/// </summary>
public sealed partial class CategoryChipItem : ObservableObject
{
    public CategoryChipItem(string key, string label, bool isSelected = false)
    {
        Key = key;
        Label = label;
        IsSelected = isSelected;
    }

    public string Key { get; }

    public string Label { get; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

/// <summary>
/// Represents a selectable stream line for the active channel (e.g. 线路 1 (24ms)).
/// </summary>
public sealed record StreamLineOption(
    string Name,
    string StreamUrl,
    int LatencyMs,
    string QualityLabel)
{
    public string DisplayLabel => LatencyMs switch
    {
        > 0 => $"{Name} ({LatencyMs}ms)",
        < 0 => $"{Name} ({"Channel_LatencyTimeout".GetLocalized()})",
        _ => Name,
    };
}

/// <summary>
/// Observable channel item bound to the virtualized ItemsView inside the floating Acrylic drawer.
/// Uses cached/shared brushes to prevent per-frame brush allocations during scrolling.
/// </summary>
public sealed partial class ChannelItemViewModel : ObservableObject
{
    private static readonly SolidColorBrush LatencyGoodBrush = new(Color.FromArgb(0xFF, 0x34, 0xD3, 0x99));
    private static readonly SolidColorBrush LatencyWarnBrush = new(Color.FromArgb(0xFF, 0xFB, 0xBF, 0x24));
    private static readonly SolidColorBrush LatencyBadBrush = new(Color.FromArgb(0xFF, 0xF8, 0x71, 0x71));
    private static readonly SolidColorBrush LatencyUnknownBrush = new(Color.FromArgb(0xFF, 0x64, 0x74, 0x8B));
    private static readonly SolidColorBrush FavoriteActiveBrush = new(Color.FromArgb(0xFF, 0xFB, 0xBF, 0x24));
    private static readonly SolidColorBrush FavoriteInactiveBrush = new(Color.FromArgb(0x80, 0x94, 0xA3, 0xB8));

    private SolidColorBrush? _cachedBadgeBrush;
    private BitmapImage? _cachedLogoImage;
    private bool _logoImageResolved;

    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string ShortCode { get; init; } = string.Empty;

    public string BadgeColorHex { get; init; } = "#2563EB";

    public string? LogoUrl { get; init; }

    public string GroupKey { get; init; } = "all";

    public string GroupName { get; init; } = "全部";

    public string StreamUrl { get; init; } = string.Empty;

    public IReadOnlyList<StreamLineOption> Lines { get; init; } = [];

    public string Resolution { get; init; } = "1080P";

    public int Fps { get; init; } = 60;

    public bool Is4KHdr { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LatencyText))]
    [NotifyPropertyChangedFor(nameof(LatencyDotBrush))]
    public partial int LatencyMs { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FavoriteGlyph))]
    [NotifyPropertyChangedFor(nameof(FavoriteBrush))]
    [NotifyPropertyChangedFor(nameof(FavoriteToolTip))]
    public partial bool IsFavorite { get; set; }

    [ObservableProperty]
    public partial string CurrentProgramTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double CurrentProgramProgress { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveIndicatorVisibility))]
    public partial bool IsPlaying { get; set; }

    public string LatencyText => LatencyMs switch
    {
        > 0 => $"{LatencyMs}ms",
        < 0 => "Channel_LatencyTimeout".GetLocalized(),
        _ => "--",
    };

    public string QualityDisplay => $"{Resolution} {Fps}fps";

    public double ProgressPercent => Math.Clamp(CurrentProgramProgress * 100.0, 0, 100);

    public string ProgressPercentText => $"{(int)Math.Round(ProgressPercent)}%";

    public Visibility ProgressPercentVisibility => Is4KHdr ? Visibility.Collapsed : Visibility.Visible;

    public bool HasLogoUrl => !string.IsNullOrWhiteSpace(LogoUrl) &&
        Uri.TryCreate(LogoUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    public BitmapImage? LogoImage
    {
        get
        {
            if (!_logoImageResolved)
            {
                _logoImageResolved = true;
                if (!string.IsNullOrWhiteSpace(LogoUrl) &&
                    Uri.TryCreate(LogoUrl, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    _cachedLogoImage = new BitmapImage(uri)
                    {
                        DecodePixelWidth = 84,
                        DecodePixelType = DecodePixelType.Physical,
                    };
                }
            }

            return _cachedLogoImage;
        }
    }

    public Visibility LogoImageVisibility => HasLogoUrl ? Visibility.Visible : Visibility.Collapsed;

    public Visibility ShortCodeVisibility => HasLogoUrl ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ActiveIndicatorVisibility => IsPlaying ? Visibility.Visible : Visibility.Collapsed;

    public Visibility UhdBadgeVisibility => Is4KHdr ? Visibility.Visible : Visibility.Collapsed;

    public string FavoriteGlyph => IsFavorite ? "\uE735" : "\uE734";

    public string FavoriteToolTip => IsFavorite
        ? "Channel_UnfavoriteToolTip".GetLocalized()
        : "Channel_FavoriteToolTip".GetLocalized();

    public SolidColorBrush FavoriteBrush => IsFavorite ? FavoriteActiveBrush : FavoriteInactiveBrush;

    public SolidColorBrush BadgeBrush => _cachedBadgeBrush ??= new SolidColorBrush(ParseHexColor(BadgeColorHex));

    public SolidColorBrush LatencyDotBrush => LatencyMs switch
    {
        < 0 => LatencyBadBrush,
        0 => LatencyUnknownBrush,
        <= 150 => LatencyGoodBrush,
        <= 400 => LatencyWarnBrush,
        _ => LatencyBadBrush,
    };

    private static Color ParseHexColor(string hex)
    {
        if (string.IsNullOrWhiteSpace(hex))
        {
            return Color.FromArgb(0xFF, 0x25, 0x63, 0xEB);
        }

        var span = hex.AsSpan().TrimStart('#');
        if (span.Length == 6 &&
            byte.TryParse(span[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) &&
            byte.TryParse(span[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) &&
            byte.TryParse(span[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return Color.FromArgb(0xFF, r, g, b);
        }

        return Color.FromArgb(0xFF, 0x25, 0x63, 0xEB);
    }
}
