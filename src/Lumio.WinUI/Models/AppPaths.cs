// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.Windows.Storage;
using Lumio.WinUI.Helpers;

namespace Lumio.WinUI.Models;

public static class AppPaths
{
    private const string Publisher = "hippieZhou";
    private const string Product = "Lumio";
    private const string DataDirectoryName = "Data";
    private const string LogDirectoryName = "Logs";

    public const string DefaultDatabaseFileName = "data.db";
    public const string DefaultDataFileName = "data.json";
    public const string DefaultLogFileName = "log-.txt";

    public static string GetDatabasePath(string dbFileName = DefaultDatabaseFileName)
    {
        return GetFilePath(GetLocalFolderPath(), dbFileName, nameof(dbFileName));
    }

    public static string GetDataFilePath(string fileName = DefaultDataFileName)
    {
        return GetFilePath(GetDataFolderPath(), fileName, nameof(fileName));
    }

    public static string GetLogFilePath(string fileName = DefaultLogFileName)
    {
        return GetFilePath(GetLogRootPath(), fileName, nameof(fileName));
    }

    public static string GetDataFolderPath()
    {
        return GetFolderPath(DataDirectoryName);
    }

    public static string GetLogRootPath()
    {
        return GetFolderPath(LogDirectoryName);
    }

    public static string GetLocalFolderPath()
    {
        var folderPath = GetApplicationData().LocalPath;
        Directory.CreateDirectory(folderPath);

        return folderPath;
    }

    private static string GetFolderPath(string folderName)
    {
        var folderPath = Path.Combine(GetLocalFolderPath(), folderName);
        Directory.CreateDirectory(folderPath);

        return folderPath;
    }

    private static string GetFilePath(string folderPath, string fileName, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName, parameterName);

        if (!string.Equals(fileName, Path.GetFileName(fileName), StringComparison.Ordinal))
        {
            throw new ArgumentException("A file name must not contain a directory path.", parameterName);
        }

        return Path.Combine(folderPath, fileName);
    }

    private static ApplicationData GetApplicationData()
    {
        return RuntimeHelper.IsPackaged ?
            ApplicationData.GetDefault() :
            ApplicationData.GetForUnpackaged(Publisher, Product);
    }
}