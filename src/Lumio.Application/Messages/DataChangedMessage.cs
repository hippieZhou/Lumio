// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Messages;

/// <summary>
/// Cross-module domain event published automatically by <c>Dispatcher</c>
/// whenever an <c>IMutationCommand</c> completes successfully.
/// </summary>
public sealed record DataChangedMessage(string Source, DateTimeOffset TimestampUtc);
