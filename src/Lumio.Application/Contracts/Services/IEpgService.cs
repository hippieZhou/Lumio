// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Contracts.Services;

/// <summary>
/// Fetches and parses XMLTV (plain XML or gzipped .xml.gz) EPG feeds and persists active programs to SQLite.
/// </summary>
public interface IEpgService
{
    /// <summary>
    /// Downloads and imports programs from one or more comma-separated XMLTV URLs (from M3U <c>url-tvg</c> / <c>x-tvg-url</c>).
    /// Returns the number of imported program entries.
    /// </summary>
    Task<int> SyncFromUrlsAsync(string epgUrls, CancellationToken cancellationToken = default);
}
