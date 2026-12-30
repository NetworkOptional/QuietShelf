using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuietShelf.App.ViewModels;
using QuietShelf.App.Views;
using QuietShelf.Core.Interfaces;
using QuietShelf.Data;
using QuietShelf.Services.Network;
using QuietShelf.Services.Updates;

namespace QuietShelf.App;

public sealed partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            string appVersion = typeof(App).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?.Split('+')[0] ?? "0.1.0";

            StoragePaths storagePaths = StoragePaths.CreateDefault();
            storagePaths.EnsureDirectoriesExist();

            var services = new ServiceCollection();
            ConfigureServices(services, storagePaths, appVersion);
            ServiceProvider serviceProvider = services.BuildServiceProvider();

            using (IServiceScope scope = serviceProvider.CreateScope())
            {
                DatabaseInitializer initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
                initializer.InitializeAsync().GetAwaiter().GetResult();
            }

            MainWindowViewModel viewModel = serviceProvider.GetRequiredService<MainWindowViewModel>();
            viewModel.LoadSummaryAsync().GetAwaiter().GetResult();

            var backgroundCts = new CancellationTokenSource();
            UpdateCheckerService updateChecker = serviceProvider.GetRequiredService<UpdateCheckerService>();
            _ = updateChecker.RunAutomaticTimerLoopAsync(backgroundCts.Token);

            desktop.MainWindow = new MainWindow
            {
                DataContext = viewModel
            };

            desktop.ShutdownRequested += (_, _) =>
            {
                backgroundCts.Cancel();
                backgroundCts.Dispose();
                serviceProvider.Dispose();
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ConfigureServices(IServiceCollection services, StoragePaths paths, string appVersion)
    {
        services.AddLogging(builder => builder.AddConsole());
        services.AddSingleton(paths);

        services.AddDbContext<QuietShelfDbContext>(options =>
            options.UseSqlite($"Data Source={paths.DatabasePath}"));

        services.AddSingleton<IBackupService>(sp =>
            new SqliteBackupService(sp.GetRequiredService<StoragePaths>(), appVersion));

        services.AddScoped<DatabaseInitializer>();

        services.AddSingleton<INetworkConsentGate>(sp =>
            new NetworkConsentGate(
                NetworkConsentGate.CreateDefaultHttpClient(appVersion),
                sp.GetService<ILogger<NetworkConsentGate>>()));

        services.AddSingleton(sp =>
            new UpdateCheckerService(
                paths.DataDirectory,
                appVersion,
                sp.GetRequiredService<INetworkConsentGate>(),
                logger: sp.GetService<ILogger<UpdateCheckerService>>()));

        services.AddSingleton<IUpdateCheckerService>(sp => sp.GetRequiredService<UpdateCheckerService>());

        services.AddTransient(sp =>
            new MainWindowViewModel(
                appVersion,
                sp.GetRequiredService<QuietShelfDbContext>(),
                sp.GetRequiredService<INetworkConsentGate>(),
                sp.GetRequiredService<IUpdateCheckerService>()));
    }
}
