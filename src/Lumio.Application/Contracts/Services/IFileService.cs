// Copyright (c) hippieZhou. All rights reserved.

namespace Lumio.Application.Contracts.Services;

public readonly record struct ProgressChanged(long BytesCopied, long TotalBytes)
{
    public double PercentComplete => TotalBytes <= 0 ? 100d : Math.Clamp(BytesCopied * 100.0 / TotalBytes, 0, 100);
}

public interface IFileService
{
    Task<T?> ReadAsync<T>(string folderPath, string fileName);

    Task SaveAsync<T>(string folderPath, string fileName, T content);

    void Delete(string folderPath, string fileName);

    Task CopyFileWithProgressAsync(
        string sourceFilePath,
        string destinationFilePath,
        IProgress<ProgressChanged>? progress = null,
        CancellationToken cancellationToken = default);
}
