// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Activation;

public interface IActivationHandler
{
    public bool CanHandle(object args);

    public Task HandleAsync(object args);
}
