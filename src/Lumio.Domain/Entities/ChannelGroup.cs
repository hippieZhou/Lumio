// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Domain.Entities;

/// <summary>
/// Represents a logical channel category (e.g. 央视, 卫视, 体育, 4K HDR).
/// </summary>
public sealed class ChannelGroup : EntityBase
{
    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }

    public ICollection<Channel> Channels { get; set; } = [];
}
