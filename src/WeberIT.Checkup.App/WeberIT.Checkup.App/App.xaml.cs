
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Windows;
using WeberIT.Checkup.App.Infrastructure.Persistence;
using WeberIT.Checkup.App.Repositories;
using WeberIT.Checkup.App.Repositories.Interfaces;
using WeberIT.Checkup.App.Services;
using WeberIT.Checkup.App.Services.Assessment;
using WeberIT.Checkup.App.Services.Cleanup;
using WeberIT.Checkup.App.Services.Comparison;
using WeberIT.Checkup.App.Services.Devices;
using WeberIT.Checkup.App.Services.Hardware;
using WeberIT.Checkup.App.Services.Interfaces;
using WeberIT.Checkup.App.Services.Maintenance;
using WeberIT.Checkup.App.Services.Reports;
using WeberIT.Checkup.App.Services.Scanners;
using WeberIT.Checkup.App.Services.Security;
using WeberIT.Checkup.App.Services.Startup;
using WeberIT.Checkup.App.Services.Storage;
using WeberIT.Checkup.App.Services.Tasks;
using WeberIT.Checkup.App.Services.Updates;
using WeberIT.Checkup.App.Services.Windows;
using WeberIT.Checkup.App.ViewModels;
using WeberIT.Checkup.App.Views.Pages;

namespace WeberIT.Checkup.App;

public partial class App : Application
{
    private readonly IHost _host;

    /*
     * Sprint 55.14.27b
     *
     * Der reguläre Anwendungshost wird
     * nur gestoppt, wenn er tatsächlich
     * erfolgreich gestartet wurde.
     *
     * Dies schützt insbesondere vorzeitig
     * abgebrochene Anwendungsstarts.
     */
    private bool _hostStarted;

    public App()
    {
        Infrastructure.WindowLayout.Register();
        _host =
            Host.CreateDefaultBuilder()
                .ConfigureServices(
                    (context, services) =>
                    {
                        services.AddSingleton<DatabasePaths>();
                        services.AddSingleton<DatabaseConnectionFactory>();
                        services.AddSingleton<DatabaseInitializer>();

                        services.AddSingleton<MainViewModel>();
                        services.AddSingleton<MainWindow>();

                        services.AddSingleton<DashboardViewModel>();
                        services.AddSingleton<DashboardView>();

                        services.AddSingleton<CheckupViewModel>();
                        services.AddSingleton<CheckupView>();

                        services.AddSingleton<MaintenanceViewModel>();
                        services.AddSingleton<MaintenanceView>();

                        services.AddSingleton<
                            INavigationService,
                            NavigationService>();

                        services.AddSingleton<
                            IDialogService,
                            DialogService>();

                        services.AddSingleton<
                            IFileDialogService,
                            FileDialogService>();

                        services.AddSingleton<
                            IDiagnosticPdfReportService,
                            DiagnosticPdfReportService>();

                        /*
                         * Der bisherige fachliche PDF-Dienst
                         * bleibt unverändert erhalten.
                         */
                        services.AddSingleton<
                            CustomerCheckupPdfReportService>();

                        /*
                         * Nach außen bleibt weiterhin nur
                         * ICustomerCheckupPdfReportService
                         * maßgeblich.
                         *
                         * Der Branding-Dienst ergänzt den
                         * bestehenden Bericht anschließend
                         * vollständig offline.
                         */
                        services.AddSingleton<
                            ICustomerCheckupPdfReportService,
                            BrandedCustomerCheckupPdfReportService>();

                        services.AddSingleton<
                            ICustomerCheckupComparisonService,
                            CustomerCheckupComparisonService>();

                        services.AddSingleton<
                            ICheckupTaskActionExecutionCoordinator,
                            CheckupTaskActionExecutionCoordinator>();

                        services.AddSingleton<
                            IGuidedTaskActionLauncher,
                            GuidedTaskActionLauncher>();

                        services.AddSingleton<
                            IDeviceIdentityService,
                            DeviceIdentityService>();

                        services.AddSingleton<CustomerDevicesViewModel>();
                        services.AddSingleton<CustomersViewModel>();
                        services.AddSingleton<CustomersView>();

                        services.AddTransient<CustomerEditViewModel>();

                        services.AddSingleton<
                            IMaintenanceProcessRunner,
                            MaintenanceProcessRunner>();

                        services.AddSingleton<
                            IProgramUpdateActionExecutor,
                            ProgramUpdateActionExecutor>();

                        services.AddSingleton<CleanupActionExecutor>();

                        services.AddSingleton<
                            BrowserCacheCleanupExecutor>();

                        services.AddSingleton<
                            WindowsTemporaryFilesCleanupExecutor>();

                        services.AddSingleton<
                            ICleanupActionExecutor,
                            ControlledCleanupActionExecutor>();

                        services.AddSingleton<
                            ISystemFileChecker,
                            SystemFileChecker>();

                        services.AddSingleton<
                            IWindowsImageRepairService,
                            WindowsImageRepairService>();

                        services.AddSingleton<
                            ICustomerRepository,
                            SQLiteCustomerRepository>();

                        services.AddSingleton<
                            ICustomerService,
                            CustomerService>();

                        services.AddSingleton<
                            IWindowsInformationProvider,
                            WindowsInformationProvider>();

                        services.AddSingleton<
                            IHardwareInformationProvider,
                            HardwareInformationProvider>();

                        services.AddSingleton<
                            IStorageInformationProvider,
                            StorageInformationProvider>();

                        services.AddSingleton<
                            ICleanupPotentialProvider,
                            CleanupPotentialProvider>();

                        // =========================================
                        // SCHRITT 55.14.34d
                        // BEREINIGUNGS-ZWISCHENPRÜFUNG
                        // =========================================

                        /*
                         * Eigenständige, ausschließlich
                         * lesende Zwischenprüfung einzelner
                         * Bereinigungskategorien.
                         *
                         * Verwendet die bereits registrierten:
                         *
                         * - IDeviceInformationScanner
                         * - IDeviceIdentityService
                         * - ICheckupTaskActionExecutionCoordinator
                         * - ICustomerService
                         *
                         * Die normale Bereinigungsanalyse
                         * bleibt unverändert.
                         *
                         * Eingangsscan und Abschlussscan
                         * werden nicht überschrieben.
                         *
                         * Die Registrierung allein führt
                         * weder eine Analyse noch eine
                         * Bereinigung aus.
                         */
                        services.AddSingleton<
                            CleanupPotentialIntermediateScanService>();

                        services.AddSingleton<StartupCommandAnalyzer>();
                        services.AddSingleton<ShellLinkTargetReader>();
                        services.AddSingleton<StartupRegistrySourceReader>();
                        services.AddSingleton<StartupFolderSourceReader>();

                        services.AddSingleton<
                            IStartupInformationProvider,
                            StartupInformationProvider>();

                        services.AddSingleton<
                            IDeviceDriverInformationProvider,
                            DeviceDriverInformationProvider>();

                        services.AddSingleton<
                            ISecurityInformationProvider,
                            SecurityInformationProvider>();

                        services.AddSingleton<
                            IWindowsUpdateInformationProvider,
                            WindowsUpdateInformationProvider>();

                        // =========================================
                        // STANDARD-WINGET-PROVIDER
                        // =========================================

                        /*
                         * Dieser Provider bleibt für
                         * sämtliche regulären Scans
                         * unverändert zuständig.
                         *
                         * Insbesondere:
                         *
                         * - Allgemeiner Systemcheck
                         * - Eingangsscan eines Kunden
                         * - Abschlusskontrolle
                         *
                         * Die neue Quellenprüfung wird
                         * hier ausdrücklich NICHT
                         * global eingeschaltet.
                         */
                        services.AddSingleton<
                            IProgramUpdateInformationProvider,
                            ProgramUpdateInformationProvider>();

                        // =========================================
                        // SCHRITT 55.10.24
                        // ABGESICHERTE ZWISCHENPRÜFUNG
                        // =========================================

                        /*
                         * Prüft, ob die öffentliche
                         * WinGet-Quelle über HTTPS
                         * erreichbar ist und eine
                         * gezielte Quellenaktualisierung
                         * erfolgreich durchgeführt
                         * werden konnte.
                         */
                        services.AddSingleton<
                            WingetSourceFreshnessService>();

                        /*
                         * Dieser Provider kapselt
                         * den bisherigen WinGet-Provider.
                         *
                         * Vor einer Zwischenanalyse
                         * wird zunächst die Quelle
                         * geprüft und aktualisiert.
                         *
                         * Schlägt diese Vorprüfung
                         * fehl, liefert der Decorator
                         * ausdrücklich einen nicht
                         * zuverlässigen Befund.
                         */
                        services.AddSingleton<
                            FreshnessCheckedProgramUpdateInformationProvider>();

                        /*
                         * Der Zwischenprüfungsdienst
                         * erhält ausdrücklich den
                         * abgesicherten Provider.
                         *
                         * Die restlichen Abhängigkeiten
                         * stammen unverändert aus
                         * der bestehenden DI-Struktur.
                         *
                         * Dadurch wird der normale
                         * IProgramUpdateInformationProvider
                         * nicht überschrieben.
                         */
                        services.AddSingleton<
                            ProgramUpdateIntermediateScanService>(
                            serviceProvider =>
                                new ProgramUpdateIntermediateScanService(
                                    serviceProvider.GetRequiredService<
                                        FreshnessCheckedProgramUpdateInformationProvider>(),

                                    serviceProvider.GetRequiredService<
                                        IDeviceInformationScanner>(),

                                    serviceProvider.GetRequiredService<
                                        IDeviceIdentityService>(),

                                    serviceProvider.GetRequiredService<
                                        ICheckupTaskActionExecutionCoordinator>(),

                                    serviceProvider.GetRequiredService<
                                        ICustomerService>()));

                        // =========================================
                        // ÜBRIGE SYSTEMDIENSTE
                        // =========================================

                        services.AddSingleton<
                            IRestartInformationProvider,
                            RestartInformationProvider>();

                        services.AddSingleton<
                            IDeviceInformationScanner,
                            DeviceInformationScanner>();

                        services.AddSingleton<
                            IHardwareInformationScanner,
                            HardwareInformationScanner>();

                        services.AddSingleton<
                            IOperatingSystemInformationScanner,
                            OperatingSystemInformationScanner>();

                        services.AddSingleton<
                            IStorageInformationScanner,
                            StorageInformationScanner>();

                        services.AddSingleton<
                            ICleanupPotentialScanner,
                            CleanupPotentialScanner>();

                        services.AddSingleton<
                            IStartupInformationScanner,
                            StartupInformationScanner>();

                        services.AddSingleton<
                            IDeviceDriverInformationScanner,
                            DeviceDriverInformationScanner>();

                        services.AddSingleton<
                            ISecurityInformationScanner,
                            SecurityInformationScanner>();

                        services.AddSingleton<
                            IWindowsUpdateInformationScanner,
                            WindowsUpdateInformationScanner>();

                        services.AddSingleton<
                            IProgramUpdateInformationScanner,
                            ProgramUpdateInformationScanner>();

                        services.AddSingleton<
                            IRestartInformationScanner,
                            RestartInformationScanner>();

                        services.AddSingleton<
                            ICheckupScanner,
                            CheckupScanner>();

                        services.AddSingleton<
                            ISystemConditionAssessmentService,
                            SystemConditionAssessmentService>();

                        services.AddSingleton<
                            IHardwareConditionAssessmentService,
                            HardwareConditionAssessmentService>();

                        services.AddSingleton<
                            ICheckupAssessmentService,
                            CheckupAssessmentService>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            StorageAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            CleanupPotentialAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            StartupAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            DeviceDriverAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            MemoryAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            TpmAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            OperatingSystemAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            AntivirusAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            FirewallAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            UserAccountControlAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            SecurityCenterAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            DriveEncryptionAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            SecureBootAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            WindowsUpdateAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            RestartAssessmentRule>();

                        services.AddSingleton<
                            ICheckupAssessmentRule,
                            ProgramUpdateAssessmentRule>();
                    })
                .Build();
    }

    public IServiceProvider Services =>
        _host.Services;

    protected override async void OnStartup(
        StartupEventArgs e)
    {
        // =========================================
        // REGULÄRER ANWENDUNGSSTART
        // =========================================

        /*
         * Sprint 55.14.27b:
         *
         * Der inzwischen verworfene
         * separate Windows-Temp-Worker
         * wird hier nicht mehr behandelt.
         *
         * Der normale Programmstart
         * bleibt unverändert.
         */

        var databasePaths =
            _host.Services.GetRequiredService<DatabasePaths>();

        var databaseInitializer =
            _host.Services.GetRequiredService<DatabaseInitializer>();

        try
        {
            databaseInitializer.Initialize();
        }
        catch (Exception exception)
        {
            var dialogService =
                _host.Services.GetRequiredService<IDialogService>();

            dialogService.ShowError(
                "Datenbank nicht verfügbar",
                $"""
                 Die portable Datenbank konnte nicht geöffnet oder angelegt werden.

                 Datenbankpfad:
                 {databasePaths.DatabaseFilePath}

                 Prüfe bitte, ob der Programmordner und der verwendete Datenträger beschreibbar ist. Stelle außerdem sicher, dass der USB-Stick nicht schreibgeschützt oder entfernt wurde.

                 Technische Ursache:
                 {exception.Message}

                 Die Anwendung wird beendet, damit keine Daten an einem falschen Speicherort angelegt werden.
                 """);

            Shutdown(
                -1);

            return;
        }

        await _host.StartAsync();

        /*
         * Erst nach erfolgreichem Start
         * darf OnExit den Host stoppen.
         */
        _hostStarted = true;

        var mainWindow =
            _host.Services.GetRequiredService<MainWindow>();

        mainWindow.Show();

        base.OnStartup(
            e);
    }

    protected override async void OnExit(
        ExitEventArgs e)
    {
        /*
         * Auch bei einem vorzeitig
         * abgebrochenen Anwendungsstart
         * darf kein nicht gestarteter
         * Host gestoppt werden.
         */
        if (_hostStarted)
        {
            await _host.StopAsync();
        }

        _host.Dispose();

        base.OnExit(
            e);
    }
}
