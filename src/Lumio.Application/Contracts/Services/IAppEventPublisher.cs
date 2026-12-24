// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Contracts.Services;

public interface IAppEventPublisher
{
    void Publish<TMessage>(TMessage message)
        where TMessage : class;
}
