// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.Mvvm.Messaging;
using Lumio.Application.Contracts.Services;

namespace Lumio.WinUI.Services;

/// <summary>
/// Bridges Application-layer <see cref="IAppEventPublisher"/> events to CommunityToolkit's <see cref="IMessenger"/>.
/// </summary>
public sealed class MessengerEventPublisher : IAppEventPublisher
{
    private readonly IMessenger _messenger;

    public MessengerEventPublisher(IMessenger messenger)
    {
        _messenger = messenger;
    }

    public void Publish<TMessage>(TMessage message)
        where TMessage : class
    {
        _messenger.Send(message);
    }
}
