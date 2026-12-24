// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services.Settings;

public interface IActiveSourceSettings
{
    Guid? ActiveSourceId { get; }

    Task InitializeAsync();

    Task SetActiveSourceIdAsync(Guid? sourceId);
}
