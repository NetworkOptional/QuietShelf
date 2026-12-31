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
using QuietShelf.Services.Barcode;
using QuietShelf.Services.Catalog;
using QuietShelf.Services.Lookups;
using QuietShelf.Services.Media;
using QuietShelf.Services.Network;
using QuietShelf.Services.Printing;
using QuietShelf.Services.Transfer;
using QuietShelf.Services.Updates;

namespace QuietShelf.App;

/// <summary>
/// Composition root for QuietShelf: wires Microsoft.Extensions.DependencyInjection services,
/// initializes local SQLite migrations and launches the main Avalonia window.
/// </summary>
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

            IDbContextFactory<QuietShelfDbContext> dbFactory = serviceProvider.GetRequiredService<IDbContextFactory<QuietShelfDbContext>>();
            IBackupService backupService = serviceProvider.GetRequiredService<IBackupService>();
            using (QuietShelfDbContext initDb = dbFactory.CreateDbContext())
            {
                var initializer = new DatabaseInitializer(initDb, backupService);
                initializer.InitializeAsync().GetAwaiter().GetResult();
            }

            MainWindowViewModel viewModel = serviceProvider.GetRequiredService<MainWindowViewModel>();
            viewModel.LoadUiPreferencesAsync().GetAwaiter().GetResult();
            viewModel.RefreshCollectionAsync().GetAwaiter().GetResult();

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

        services.AddDbContextFactory<QuietShelfDbContext>(options =>
            options.UseSqlite($"Data Source={paths.DatabasePath}"));

        services.AddSingleton<IBackupService>(sp =>
            new SqliteBackupService(sp.GetRequiredService<StoragePaths>(), appVersion));

        services.AddSingleton<ICatalogService, CatalogService>();
        services.AddSingleton<ICoverArtService, CoverArtService>();
        services.AddSingleton<IBarcodeDecoder, BarcodeImageDecoder>();
        services.AddSingleton<ICatalogTransferService, CatalogTransferService>();
        services.AddSingleton<ICatalogPdfService, CatalogPdfService>();

        services.AddSingleton<INetworkConsentGate>(sp =>
            new NetworkConsentGate(
                NetworkConsentGate.CreateDefaultHttpClient(appVersion),
                sp.GetService<ILogger<NetworkConsentGate>>()));

        services.AddSingleton<IPreservationLookupProvider, DoesItPlayLookupProvider>();
        services.AddSingleton<IGameMetadataProvider, WikidataMetadataProvider>();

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
                sp.GetRequiredService<ICatalogService>(),
                sp.GetRequiredService<ICoverArtService>(),
                sp.GetRequiredService<IBackupService>(),
                sp.GetRequiredService<INetworkConsentGate>(),
                sp.GetRequiredService<IUpdateCheckerService>(),
                sp.GetRequiredService<IBarcodeDecoder>(),
                sp.GetRequiredService<ICatalogTransferService>(),
                sp.GetRequiredService<ICatalogPdfService>(),
                sp.GetRequiredService<IPreservationLookupProvider>(),
                sp.GetRequiredService<IGameMetadataProvider>(),
                sp.GetRequiredService<IDbContextFactory<QuietShelfDbContext>>()));
    }
}
