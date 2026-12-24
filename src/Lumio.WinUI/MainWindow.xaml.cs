// Copyright (c) hippieZhou. All rights reserved.

using CommunityToolkit.WinUI;
using Lumio.WinUI.Contracts.Services.Settings;
using Microsoft.UI.Xaml;
using Serilog;

namespace Lumio.WinUI;

public sealed partial class MainWindow : WindowEx
{
    public MainWindow()
    {
        InitializeComponent();
        this.CenterOnScreen();
        Title = "AppDisplayName".GetLocalized() ?? "Lumio.WinUI";

        Closed += OnShellWindowClosed;
    }

    private async void OnShellWindowClosed(object sender, WindowEventArgs args)
    {
        Closed -= OnShellWindowClosed;

        try
        {
            await App.GetService<ILastPlayedChannelSettings>().FlushAsync();
        }
        catch
        {
            // Ignore persistence errors during shutdown.
        }

        if (App.Current is App app)
        {
            try
            {
                using var stopCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                await app.Host.StopAsync(stopCts.Token);
            }
            catch
            {
                // Do not hang shutdown if a hosted service times out.
            }

            // Dispose host off the UI thread with a short timeout so native media teardown cannot stall exit.
            try
            {
                await Task.Run(() =>
                {
                    try
                    {
                        app.Host.Dispose();
                    }
                    catch
                    {
                        // Ignore disposal errors during process exit.
                    }
                }).WaitAsync(TimeSpan.FromMilliseconds(600));
            }
            catch (TimeoutException)
            {
                // Proceed with exit if native teardown exceeds budget.
            }
        }

        await Log.CloseAndFlushAsync();

        App.Current.Exit();
        Environment.Exit(0);
    }
}
