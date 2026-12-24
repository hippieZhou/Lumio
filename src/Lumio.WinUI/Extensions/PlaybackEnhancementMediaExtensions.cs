// Copyright (c) hippieZhou. All rights reserved.

using LibVLCSharp.Shared;
using Lumio.Domain.Options;

namespace Lumio.WinUI.Extensions;

public static class PlaybackEnhancementMediaExtensions
{
    /// <summary>
    /// Applies per-stream enhancement options (deinterlacing, sharpen with 4K safety guard,
    /// network/live caching, and reconnect) to a LibVLC <see cref="Media"/> instance.
    /// </summary>
    public static void ApplyToMedia(
        this PlaybackEnhancementOptions options,
        Media media,
        int? videoWidth = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(media);

        foreach (var opt in options.BuildMediaOptions(videoWidth))
        {
            media.AddOption(opt);
        }
    }
}
