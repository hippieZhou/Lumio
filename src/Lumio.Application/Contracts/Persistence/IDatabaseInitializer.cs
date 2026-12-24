// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Contracts.Persistence;

public interface IDatabaseInitializer
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
}