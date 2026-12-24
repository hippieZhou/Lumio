// Copyright (c) hippieZhou. All rights reserved.

using System.Text;
using Lumio.Application.Contracts.Services;
using Lumio.Domain.Helpers;

namespace Lumio.Infrastructure.Services;

public sealed class FileService : IFileService
{
    private const int CopyBufferSize = 1024 * 1024;

    public async Task<T?> ReadAsync<T>(string folderPath, string fileName)
    {
        var path = Path.Combine(folderPath, fileName);
        if (File.Exists(path))
        {
            var json = await File.ReadAllTextAsync(path, Encoding.UTF8).ConfigureAwait(false);
            return await Json.ToObjectAsync<T>(json).ConfigureAwait(false);
        }

        return default;
    }

    public async Task SaveAsync<T>(string folderPath, string fileName, T content)
    {
        if (!Directory.Exists(folderPath))
        {
            Directory.CreateDirectory(folderPath);
        }

        var fileContent = await Json.StringifyAsync(content).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(folderPath, fileName), fileContent, Encoding.UTF8).ConfigureAwait(false);
    }

    public void Delete(string folderPath, string fileName)
    {
        if (!string.IsNullOrWhiteSpace(fileName))
        {
            var path = Path.Combine(folderPath, fileName);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    public async Task CopyFileWithProgressAsync(
        string sourceFilePath,
        string destinationFilePath,
        IProgress<ProgressChanged>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFilePath);

        var sourcePath = Path.GetFullPath(sourceFilePath);
        var destPath = Path.GetFullPath(destinationFilePath);

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("Source file was not found.", sourcePath);
        }

        if (string.Equals(sourcePath, destPath, StringComparison.OrdinalIgnoreCase))
        {
            var length = new FileInfo(sourcePath).Length;
            progress?.Report(new ProgressChanged(length, length));
            return;
        }

        var destDirectory = Path.GetDirectoryName(destPath);
        if (!string.IsNullOrEmpty(destDirectory))
        {
            Directory.CreateDirectory(destDirectory);
        }

        var totalBytes = new FileInfo(sourcePath).Length;
        progress?.Report(new ProgressChanged(0, totalBytes));

        await using var sourceStream = new FileStream(
            sourcePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: CopyBufferSize,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        await using var destStream = new FileStream(
            destPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: CopyBufferSize,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        var buffer = new byte[CopyBufferSize];
        long copied = 0;
        while (true)
        {
            var read = await sourceStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            await destStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            copied += read;
            progress?.Report(new ProgressChanged(copied, totalBytes));
        }

        progress?.Report(new ProgressChanged(totalBytes, totalBytes));
    }
}
