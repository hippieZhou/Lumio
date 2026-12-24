// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.WinUI.Contracts.Services;

public interface IActivationService
{
    public Task ActivateAsync(object activationArgs);
}
