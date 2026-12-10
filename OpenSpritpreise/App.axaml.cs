using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using OpenSpritpreise.Extensions;
using OpenSpritpreise.Services;
using OpenSpritpreise.ViewModels;
using OpenSpritpreise.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System;
using System.IO;
using OpenSpritpreise.PageTransitions;
using OpenSpritpreise.Store;
using Serilog;

namespace OpenSpritpreise;

public class App : Application
{
    private readonly IHost? _host = new HostBuilder()
        .AddServices()
        .Build();

    public event Action? BackPressed;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        _host?.Start();
        
        // BrowserConsole sink dropped: it pulls vulnerable AspNetCore.Components
        // 7.0.0 transitively; the Debug sink still covers output.
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Debug()
            .CreateLogger();

        // Opt-in diagnostic file (env var) — the Debug sink is invisible on
        // release builds, which is how the map-render failures of 2026-12-09 hid.
        var diagnosticLogPath = Environment.GetEnvironmentVariable("OPENSPRITPREISE_DIAGLOG");

        // Mapsui swallows renderer errors into Trace/Debug output that release
        // builds never show. Route them into the app log and, if configured,
        // into the diagnostic file.
        Mapsui.Logging.Logger.LogDelegate = (level, message, exception) =>
        {
            var serilogLevel = level switch
            {
                Mapsui.Logging.LogLevel.Error => Serilog.Events.LogEventLevel.Error,
                Mapsui.Logging.LogLevel.Warning => Serilog.Events.LogEventLevel.Warning,
                _ => Serilog.Events.LogEventLevel.Debug
            };
            Log.ForContext("Source", "Mapsui").Write(serilogLevel, exception, message);

            if (!string.IsNullOrWhiteSpace(diagnosticLogPath))
            {
                try
                {
                    File.AppendAllText(diagnosticLogPath,
                        $"[{level}] {message}{Environment.NewLine}{exception}{Environment.NewLine}");
                }
                catch
                {
                    // Diagnostics must never break the app.
                }
            }
        };

        var viewLocator = _host?.Services.GetService<ViewLocatorService>();
        DataTemplates.Add(viewLocator!);

        var navigationService = _host?.Services.GetRequiredService<NavigationService<MainNavigationStore>>();
        navigationService?.Navigate<AddressSelectionViewModel, CustomCrossFadePageTransition>();

        // Avalonia 12 moved data validation into the base Control class; the old
        // BindingPlugins.DataValidators hack (duplicate-validation workaround for
        // CommunityToolkit.Mvvm) no longer applies.

        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow
                {
                    DataContext = _host?.Services.GetService<MainViewModel>()
                };
                break;
            // Avalonia 12: on Android/iOS a second activity instance (e.g. relaunch
            // from the launcher while the first is still alive) re-enters the
            // lifetime; a cached MainView would then be attached twice and crash.
            // MainViewFactory is called per view and must hand out a fresh instance.
            case IActivityApplicationLifetime activityLifetime:
                activityLifetime.MainViewFactory = () => new MainView
                {
                    DataContext = _host?.Services.GetService<MainViewModel>()
                };
                break;
            case ISingleViewApplicationLifetime singleViewPlatform:
                singleViewPlatform.MainView = new MainView
                {
                    DataContext = _host?.Services.GetService<MainViewModel>()
                };
                break;
        }

        base.OnFrameworkInitializationCompleted();
    }

    public void OnBackPressed()
    {
        BackPressed?.Invoke();
    }

    public bool IsBackPressedSubscribed()
    {
        return BackPressed != null;
    }

    public static App GetCurrent()
    {
        return (App)Current!;
    }
}