// Copyright (c) hippieZhou. All rights reserved.

using System.Diagnostics;
using System.Runtime.InteropServices;
using CommunityToolkit.WinUI;
using Microsoft.WindowsAppSDK;
using Windows.ApplicationModel;
using Windows.Win32.Foundation;
// DesktopFlyouts.Wasdk also defines PInvoke.
#pragma warning disable CS0436
using Native = Windows.Win32.PInvoke;
#pragma warning restore CS0436

namespace Lumio.WinUI.Helpers;

public static class RuntimeHelper
{
    public static string WinAppSdkRuntimeDetails => $"{WinAppSdkDetails}, {RuntimeInfoAsString}, {FrameworkDescription}";

    public static string OsVersion => Environment.OSVersion.VersionString;

    public static string AppVersion
    {
        get
        {
            var version = GetAppVersion();
            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
        }
    }

    private static string WinAppSdkDetails => $"Windows App SDK {Release.Major}.{Release.Minor}";

    private static string RuntimeInfoAsString => $"Windows App Runtime {Microsoft.WindowsAppSDK.Runtime.Version.DotQuadString}";

    private static string FrameworkDescription => RuntimeInformation.FrameworkDescription;

    public static bool IsPackaged
    {
        get
        {
            uint length = 0;
            unsafe
            {
                var result = Native.GetCurrentPackageFullName(&length, new PWSTR(null));
                return result != WIN32_ERROR.APPMODEL_ERROR_NO_PACKAGE;
            }
        }
    }

    public static Version GetAppVersion()
    {
        if (IsPackaged)
        {
            var packageVersion = Package.Current.Id.Version;
            return new Version(packageVersion.Major, packageVersion.Minor, packageVersion.Build, packageVersion.Revision);
        }

        var processPath = Environment.ProcessPath
            ?? throw new InvalidOperationException("Unable to determine the current process path.");
        var fileVersion = FileVersionInfo.GetVersionInfo(processPath).FileVersion;

        if (!Version.TryParse(fileVersion, out var parsedVersion))
        {
            return new Version(1, 0, 0, 0);
        }

        return new Version(
            parsedVersion.Major,
            parsedVersion.Minor,
            Math.Max(parsedVersion.Build, 0),
            Math.Max(parsedVersion.Revision, 0));
    }

    public static string GetVersionDescription()
    {
        return $"{"AppDisplayName".GetLocalized()} - {AppVersion}";
    }
}
