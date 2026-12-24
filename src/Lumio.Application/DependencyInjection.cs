// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using Lumio.Application.Contracts.Services;
using Lumio.Application.Services;

namespace Lumio.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Lumio Active Theater services
        services.AddSingleton<IEpgMatcher, EpgMatcher>();
        services.AddSingleton<IPlaylistService, PlaylistService>();
        services.AddSingleton<ISubscriptionSourceService, SubscriptionSourceService>();

        return services;
    }
}
