
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Interfaces;

namespace WeberIT.Checkup.App.Services.Updates;

public class ProgramUpdateInformationProvider :
    IProgramUpdateInformationProvider
{
    private const int MaximumStoredUpdates = 50;

    private const int VersionTimeoutMilliseconds = 15000;

    private const int AnalysisTimeoutMilliseconds = 120000;

    private const string WingetSourceName = "winget";

    private const uint WingetNoApplicableUpdateCode =
        0x8A15002B;

    private static readonly Regex AnsiEscapeSequenceRegex =
        new(
            @"\x1B(?:[@-Z\\-_]|\[[0-?]*[ -/]*[@-~])",
            RegexOptions.Compiled);

    // Auch ein einzelnes Leerzeichen trennt Spalten. Mehrteilige Namen bleiben zusammen.
    private static readonly Regex HeaderColumnRegex = new(
        @"Available Version\b|Verfügbare Version\b|\S+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Unterstützt sowohl:
    //
    // 1 Aktualisierung verfügbar.
    // 17 Aktualisierungen verfügbar.
    // 1 upgrade available.
    // 17 upgrades available.
    // 15 packages have upgrades available.
    private static readonly Regex ReportedUpdateCountRegex =
        new(
            @"^\s*(?<count>\d+)\s+"
            + @"(?:(?:Aktualisierung(?:en|\(en\))?|(?:Upgrade|Update)(?:s|\(s\))?)"
            + @"\s+(?:verfügbar|available)"
            + @"|packages?\s+have\s+"
            + @"(?:upgrades?|updates?)\s+available)\b",
            RegexOptions.Compiled
            | RegexOptions.IgnoreCase
            | RegexOptions.Multiline
            | RegexOptions.CultureInvariant);

    public ProgramUpdateInformation GetProgramUpdateInformation()
    {
        var information = new ProgramUpdateInformation();

        // -------------------------------------------------
        // 1. WinGet-Verfügbarkeit prüfen
        // -------------------------------------------------

        var versionResult =
            RunWinget(
                ["--version"],
                VersionTimeoutMilliseconds);

        if (!versionResult.WasStarted)
        {
            information.IsWingetAvailable = false;

            information.AnalysisDetails =
                BuildUnavailableDetails(versionResult);

            return information;
        }

        if (versionResult.TimedOut)
        {
            information.IsWingetAvailable = null;

            information.AnalysisDetails =
                "Die Verfügbarkeit von WinGet konnte nicht "
                + "rechtzeitig ermittelt werden. Der "
                + "Versionsaufruf hat das Zeitlimit "
                + "überschritten.";

            return information;
        }

        if (versionResult.ExitCode != 0)
        {
            information.IsWingetAvailable = null;

            information.AnalysisDetails =
                BuildFailureDetails(
                    "WinGet wurde gefunden, der Versionsaufruf "
                    + "wurde jedoch mit einem Fehler beendet.",
                    versionResult);

            return information;
        }

        information.IsWingetAvailable = true;

        information.WingetVersion =
            CleanOutput(versionResult.StandardOutput)
                .Trim();

        // -------------------------------------------------
        // 2. Update-Analyse ausführen
        // -------------------------------------------------

        information.IsAnalysisPerformed = true;
        information.AnalysisDate = DateTime.Now;

        var analysisResult =
            RunWinget(
                [
                    "upgrade",
                    "--source",
                    WingetSourceName,
                    "--disable-interactivity",
                    "--accept-source-agreements"
                ],
                AnalysisTimeoutMilliseconds);

        var evaluated = ApplyUpgradeListingResult(information, analysisResult);
        if (evaluated.IsAnalysisSuccessful && !evaluated.IsResultTruncated
            && evaluated.AvailableUpdates.Any(IsWindowsTerminal))
        {
            // Fixed, read-only command: current user, stable Terminal only, exact package family.
            var powershell = System.IO.Path.Combine(Environment.SystemDirectory,
                "WindowsPowerShell", "v1.0", "powershell.exe");
            var terminal = RunWinget(["-NoProfile", "-NonInteractive", "-Command",
                "$ErrorActionPreference='Stop'; Get-AppxPackage -Name Microsoft.WindowsTerminal | "
                + "Where-Object { $_.PackageFamilyName -eq 'Microsoft.WindowsTerminal_8wekyb3d8bbwe' -and -not $_.IsFramework -and -not $_.IsResourcePackage -and $_.Status -eq 'Ok' } | "
                + "ForEach-Object { $_.Version.ToString() }"], VersionTimeoutMilliseconds, powershell);
            ReconcileTerminalVersion(evaluated,
                terminal.WasStarted && !terminal.TimedOut && terminal.ExitCode == 0
                && string.IsNullOrWhiteSpace(terminal.StandardError) ? terminal.StandardOutput : null);
        }
        return evaluated;
    }

    private static bool IsWindowsTerminal(AvailableProgramUpdate update) =>
        string.Equals(update.PackageId, "Microsoft.WindowsTerminal", StringComparison.OrdinalIgnoreCase)
        && string.Equals(update.Source, WingetSourceName, StringComparison.OrdinalIgnoreCase);

    internal static void ReconcileTerminalVersion(ProgramUpdateInformation information, string? output)
    {
        if (!ProgramUpdateIntermediateScan.IsReliableAnalysis(information)) return;
        var matches = information.AvailableUpdates.Where(IsWindowsTerminal).ToList();
        if (matches.Count != 1) return;
        var update = matches[0];
        var registered = output?.Trim();
        if (!Version.TryParse(registered, out var actual) || actual.Revision < 0
            || !Version.TryParse(update.AvailableVersion, out var target) || target.Revision < 0)
        {
            information.AnalysisDetails += " Windows-Terminal: registrierte AppX-Version nicht eindeutig vergleichbar; WinGet-Befund bleibt offen.";
            return;
        }

        information.AnalysisDetails += $" Windows-Terminal: WinGet meldet {update.InstalledVersion} → {update.AvailableVersion}; "
            + $"registrierte AppX-Version des aktuellen Benutzers: {actual}.";
        if (actual < target) return;
        information.AvailableUpdates.Remove(update);
        information.AvailableUpdateCount = information.AvailableUpdates.Count;
        information.AnalysisDetails += " Ziel nachweislich erreicht; widersprüchliches WinGet-Angebot nicht als Updatebedarf gewertet.";
    }

    // Ausschließlich für den ungefilterten, lesenden Aufruf
    // "winget upgrade --source winget" ohne Paket-ID oder --all.
    private static ProgramUpdateInformation ApplyUpgradeListingResult(
        ProgramUpdateInformation information,
        WingetExecutionResult analysisResult)
    {
        if (!analysisResult.WasStarted)
        {
            information.IsAnalysisSuccessful = false;

            information.AnalysisDetails =
                BuildFailureDetails(
                    "Die WinGet-Programupdate-Analyse "
                    + "konnte nicht gestartet werden.",
                    analysisResult);

            return information;
        }

        if (analysisResult.TimedOut)
        {
            information.IsAnalysisSuccessful = false;

            information.AnalysisDetails =
                "Die WinGet-Programupdate-Analyse wurde "
                + "nach zwei Minuten beendet, weil sie "
                + "nicht rechtzeitig abgeschlossen wurde. "
                + "Möglicherweise waren die WinGet-Quelle "
                + "oder die Internetverbindung nicht erreichbar.";

            return information;
        }

        // -------------------------------------------------
        // 3. Ausgabe und Rückgabecode gemeinsam prüfen
        // -------------------------------------------------

        /*
         * SCHRITT 44:
         *
         * WinGet kann 0x8A15002B zurückgeben,
         * wenn keine anwendbare Aktualisierung
         * gefunden wurde.
         *
         * Dieser Rückgabecode alleine beweist
         * allerdings kein erfolgreiches
         * Nullergebnis.
         *
         * Deshalb prüfen wir zuerst die Ausgabe.
         * Nur wenn diese eindeutig null Updates
         * bestätigt und keine zusätzliche
         * Fehlerausgabe vorliegt, darf der
         * spezielle Rückgabecode akzeptiert werden.
         *
         * Alle anderen von null abweichenden
         * Rückgabecodes bleiben Fehler.
         */

        var parseResult =
            ParseAvailableUpdates(
                analysisResult.StandardOutput);

        // WinGet meldet bei einer leeren Upgrade-Liste teilweise
        // "kein installiertes Paket ...", auch mit Exitcode 0.
        // Diese Meldung ist bei gezielten Paketbefehlen mehrdeutig.
        // Deshalb nur hier, fuer die ungefilterte Upgrade-Abfrage,
        // unter strenger Pruefung der vollstaendigen Ausgabe akzeptieren.
        var isConfirmedEmptyListing = !parseResult.IsRecognized
            && IsConfirmedEmptyUpgradeListing(analysisResult);

        if (isConfirmedEmptyListing)
        {
            parseResult = new ProgramUpdateParseResult
            {
                IsRecognized = true,
                ReportedUpdateCount = 0
            };
        }

        var isConfirmedNoApplicableUpdateResult =
            IsConfirmedNoApplicableUpdateResult(
                analysisResult,
                parseResult);

        if ((analysisResult.ExitCode != 0 && !isConfirmedNoApplicableUpdateResult)
            || (parseResult.Updates.Count == 0 && (!string.IsNullOrWhiteSpace(analysisResult.ErrorMessage)
                || !OnlyNotices(analysisResult.StandardError))))
        {
            information.IsAnalysisSuccessful = false;

            information.AnalysisDetails =
                BuildFailureDetails(
                    "WinGet konnte die verfügbaren "
                    + "Programmaktualisierungen aus der "
                    + "öffentlichen WinGet-Quelle nicht "
                    + "zuverlässig ermitteln.",
                    analysisResult);

            return information;
        }

        if (!parseResult.IsRecognized)
        {
            information.IsAnalysisSuccessful = false;

            var reason =
                string.IsNullOrWhiteSpace(
                    parseResult.FailureReason)
                    ? "Das Ausgabeformat konnte nicht "
                      + "zuverlässig ausgewertet werden."
                    : parseResult.FailureReason;

            information.AnalysisDetails =
                "WinGet wurde ausgeführt, aber die "
                + "Programmliste konnte nicht vollständig "
                + "überprüft werden. "
                + reason
                + " Deshalb wird keine Aussage über "
                + "die Anzahl verfügbarer Updates getroffen. "
                + BuildFailureDetails(
                    "Technische Prozessdaten:",
                    analysisResult);

            return information;
        }

        // Erfolgreiche Tabellen müssen eine passende
        // WinGet-Gesamtzahl besitzen.
        if (parseResult.ReportedUpdateCount.HasValue
            && parseResult.ReportedUpdateCount.Value
                != parseResult.Updates.Count)
        {
            information.IsAnalysisSuccessful = false;

            information.AnalysisDetails =
                "Die von WinGet gemeldete Gesamtzahl "
                + "stimmt nicht mit den vollständig "
                + "ausgewerteten Tabelleneinträgen überein. "
                + BuildFailureDetails(
                    "Technische Prozessdaten:",
                    analysisResult);

            return information;
        }

        // -------------------------------------------------
        // 4. Nur bestätigte Ergebnisse übernehmen
        // -------------------------------------------------

        information.IsAnalysisSuccessful = true;

        information.AvailableUpdateCount =
            parseResult.Updates.Count;

        information.IsResultTruncated =
            parseResult.Updates.Count
            > MaximumStoredUpdates;

        information.AvailableUpdates =
            parseResult.Updates
                .Take(MaximumStoredUpdates)
                .ToList();

        /*
         * Bei einer erfolgreichen Auswertung wird
         * zusätzlich geprüft, ob WinGet Pakete mit
         * nicht ermittelbaren Versionsnummern meldet.
         *
         * Diese Pakete werden NICHT in die Zahl
         * bestätigter Aktualisierungen aufgenommen.
         *
         * Der Hinweis erscheint lediglich in der
         * Diagnose und ermöglicht eine sachliche
         * Einordnung der Analysegrenzen.
         *
         * WinGet kann solche Hinweise sowohl auf
         * stdout als auch auf stderr ausgeben.
         */
        information.AnalysisDetails =
            BuildSuccessDetails(
                information.AvailableUpdateCount,
                information.IsResultTruncated,
                HasUnknownVersionPackagesNotice(
                    analysisResult.StandardOutput)
                || HasUnknownVersionPackagesNotice(
                    analysisResult.StandardError));

        if (isConfirmedNoApplicableUpdateResult)
        {
            information.AnalysisDetails +=
                " WinGet hat das Nullergebnis mit dem "
                + "Rückgabecode 0x8A15002B und einer "
                + "eindeutigen Meldung über fehlende "
                + "Aktualisierungen bestätigt.";
        }

        if (isConfirmedEmptyListing)
        {
            information.AnalysisDetails +=
                " Die leere ungefilterte Upgrade-Liste wurde durch WinGet "
                + "mit Rückgabecode 0 bestätigt. Dies ist kein Nachweis "
                + "für den Aktualisierungsstand aller installierten Programme.";
        }

        return information;
    }

    private static bool IsConfirmedEmptyUpgradeListing(WingetExecutionResult result)
    {
        if (!result.WasStarted || result.TimedOut || result.ExitCode != 0
            || !string.IsNullOrWhiteSpace(result.ErrorMessage)
            || !OnlyNotices(result.StandardError))
            return false;

        return CheckMessages(result.StandardOutput, installedPackageMessage: true);
    }

    private static bool OnlyNotices(string text) => CheckMessages(text, noticesOnly: true);

    private static bool CheckMessages(string output, bool installedPackageMessage = false, bool noticesOnly = false)
    {
        var emptyMessageCount = 0;
        var unknownNoticeCount = 0;

        foreach (var rawLine in CleanOutput(output).Split('\n'))
        {
            var line = rawLine.Trim();
            if (IsProgressLine(line) || Regex.IsMatch(line,
                @"^[█▒░▓ ]+\s*(?:\d{1,3}%|[\d.,]+\s*[KMGT]?B\s*/\s*[\d.,]+\s*[KMGT]?B)$"))
                continue;

            var message = line.TrimEnd('.').ToLowerInvariant();
            if (!noticesOnly && (installedPackageMessage
                ? message is "es wurde kein installiertes paket gefunden, das den eingabekriterien entspricht"
                    or "no installed package found matching input criteria"
                : message is "keine anwendbare aktualisierung gefunden" or "keine aktualisierungen verfügbar"
                    or "keine verfügbaren aktualisierungen gefunden" or "keine aktualisierung verfügbar"
                    or "es wurde kein anwendbares upgrade gefunden" or "kein anwendbares upgrade gefunden"
                    or "es wurde keine anwendbare aktualisierung gefunden"
                    or "es wurde kein verfügbares upgrade gefunden" or "kein verfügbares upgrade gefunden"
                    or "es wurde keine verfügbare aktualisierung gefunden"
                    or "no applicable upgrade found" or "no upgrades available"
                    or "no available upgrade found" or "no available upgrades"))
            {
                emptyMessageCount++;
                continue;
            }

            // Nur die bekannte, vollstaendige Hinweismeldung zulassen,
            // nicht beliebigen Text, der zufaellig --include-unknown enthaelt.
            var normalizedNotice = line.Replace("„", "").Replace("“", "")
                .Replace("”", "").Replace("\"", "");
            if (Regex.IsMatch(normalizedNotice,
                @"^(?:Mindestens [1-9][0-9]* Paket(?:e)? (?:verfügt|verfügen) über Versionsnummern, die nicht ermittelt werden können\. Verwenden Sie --include-unknown, um alle Ergebnisse anzuzeigen\.|[1-9][0-9]* package(?:\(s\)|s)? (?:have|has) version numbers that cannot be determined\. Use --include-unknown to see all results\.)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            {
                unknownNoticeCount++;
                continue;
            }

            // Keine unbekannten Warnungen, Tabellenzeilen oder
            // widerspruechlichen Summen als Nullbefund interpretieren.
            return false;
        }

        return emptyMessageCount == (noticesOnly ? 0 : 1) && unknownNoticeCount <= 1;
    }

#if DEBUG
    internal static ProgramUpdateInformation EvaluateUpgradeListingForRegression(
        string output, int? exitCode = 0, string errorOutput = "",
        bool wasStarted = true, bool timedOut = false, string processError = "")
    {
        return ApplyUpgradeListingResult(new ProgramUpdateInformation
        {
            IsWingetAvailable = true,
            IsAnalysisPerformed = true,
            AnalysisDate = DateTime.Now
        }, new WingetExecutionResult
        {
            WasStarted = wasStarted,
            TimedOut = timedOut,
            ExitCode = exitCode,
            StandardOutput = output,
            StandardError = errorOutput,
            ErrorMessage = processError
        });
    }
#endif

    // =====================================================
    // SCHRITT 44: ABGESICHERTES WINGET-NULLERGEBNIS
    // =====================================================

    private static bool IsConfirmedNoApplicableUpdateResult(
        WingetExecutionResult executionResult,
        ProgramUpdateParseResult parseResult)
    {
        ArgumentNullException.ThrowIfNull(
            executionResult);

        ArgumentNullException.ThrowIfNull(
            parseResult);

        if (!executionResult.ExitCode.HasValue)
        {
            return false;
        }

        var exitCode =
            unchecked(
                (uint)executionResult.ExitCode.Value);

        if (exitCode != WingetNoApplicableUpdateCode)
        {
            return false;
        }

        if (!executionResult.WasStarted
            || executionResult.TimedOut)
        {
            return false;
        }

        // Ein zusätzlicher Prozessfehler oder
        // eine nicht leere Fehlerausgabe verbietet
        // die positive Interpretation.
        if (!string.IsNullOrWhiteSpace(
                executionResult.ErrorMessage)
            || !string.IsNullOrWhiteSpace(
                CleanOutput(
                    executionResult.StandardError)))
        {
            return false;
        }

        // Die Standardausgabe muss ausdrücklich
        // eine bekannte Nullergebnis-Meldung
        // enthalten.
        //
        // Der Rückgabecode allein genügt nicht.
        var standardOutput =
            CleanOutput(
                executionResult.StandardOutput);

        if (!ContainsNoUpdatesMessage(standardOutput))
        {
            return false;
        }

        // Auch unser regulärer Parser muss die
        // gesamte Ausgabe als zuverlässiges
        // Nullergebnis erkannt haben.
        //
        // Eine erkannte Aktualisierung oder eine
        // widersprüchliche Gesamtzahl schließt
        // diesen Sonderfall aus.
        return parseResult.IsRecognized
            && parseResult.Updates.Count == 0
            && parseResult.ReportedUpdateCount == 0;
    }

    // =====================================================
    // WINGET-PROZESSAUSFÜHRUNG
    // =====================================================

    private static WingetExecutionResult RunWinget(
        IReadOnlyCollection<string> arguments,
        int timeoutMilliseconds, string executable = "winget.exe")
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,

                UseShellExecute = false,

                CreateNoWindow = true,

                RedirectStandardOutput = true,

                RedirectStandardError = true,

                StandardOutputEncoding = Encoding.UTF8,

                StandardErrorEncoding = Encoding.UTF8
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = new Process
            {
                StartInfo = startInfo
            };

            if (!process.Start())
            {
                return new WingetExecutionResult
                {
                    ErrorMessage =
                        "Der WinGet-Prozess konnte nicht "
                        + "gestartet werden."
                };
            }

            // Beide Streams parallel lesen.
            // Dadurch vermeiden wir einen möglichen
            // Deadlock bei umfangreicher Konsolenausgabe.
            var standardOutputTask =
                process.StandardOutput.ReadToEndAsync();

            var standardErrorTask =
                process.StandardError.ReadToEndAsync();

            var completed =
                process.WaitForExit(timeoutMilliseconds);

            if (!completed)
            {
                TryTerminateProcess(process);

                return new WingetExecutionResult
                {
                    WasStarted = true,
                    TimedOut = true
                };
            }

            var standardOutput =
                standardOutputTask
                    .GetAwaiter()
                    .GetResult();

            var standardError =
                standardErrorTask
                    .GetAwaiter()
                    .GetResult();

            return new WingetExecutionResult
            {
                WasStarted = true,
                ExitCode = process.ExitCode,
                StandardOutput = standardOutput,
                StandardError = standardError
            };
        }
        catch (Win32Exception exception)
        {
            return new WingetExecutionResult
            {
                ErrorMessage = exception.Message
            };
        }
        catch (Exception exception)
        {
            return new WingetExecutionResult
            {
                ErrorMessage = exception.Message
            };
        }
    }

    // =====================================================
    // ROBUSTE TABELLENAUSWERTUNG
    // =====================================================

    private static ProgramUpdateParseResult ParseAvailableUpdates(
        string output)
    {
        var cleanedOutput = CleanOutput(output);

        var lines =
            cleanedOutput
                .Split(
                    '\n',
                    StringSplitOptions.None)
                .Select(line => line.TrimEnd())
                .ToList();

        var separatorLineIndex =
            FindTableSeparatorLine(
                lines,
                out var tableLayout);

        // -------------------------------------------------
        // Keine Tabelle vorhanden
        // -------------------------------------------------

        if (separatorLineIndex < 1
            || tableLayout is null)
        {
            // Eine eindeutige "keine Updates"-Meldung
            // darf als erfolgreiches Nullergebnis gelten.
            //
            // Fehlt diese Meldung, sind leere oder
            // unbekannte Ausgaben nicht zuverlässig.
            if (ContainsNoUpdatesMessage(cleanedOutput))
            {
                var reportedCount =
                    TryReadReportedUpdateCount(
                        cleanedOutput);

                if (reportedCount.HasValue
                    && reportedCount.Value != 0)
                {
                    return ParseFailure(
                        "Die WinGet-Ausgabe enthält "
                        + "widersprüchliche Angaben "
                        + "zur Anzahl der Updates.");
                }

                return new ProgramUpdateParseResult
                {
                    IsRecognized = true,

                    Updates =
                        new List<AvailableProgramUpdate>(),

                    ReportedUpdateCount = 0
                };
            }

            return ParseFailure(
                "Es wurde weder eine eindeutig "
                + "erkennbare Update-Tabelle noch "
                + "eine bestätigte Meldung über "
                + "fehlende Updates gefunden.");
        }

        // -------------------------------------------------
        // Eindeutige Tabellenstruktur gefunden
        // -------------------------------------------------

        var updates = new List<AvailableProgramUpdate>();

        var packageIds =
            new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

        int? reportedUpdateCount = null;

        var summaryFound = false;

        for (var lineIndex = separatorLineIndex + 1;
             lineIndex < lines.Count;
             lineIndex++)
        {
            var line = lines[lineIndex];

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (IsProgressLine(line))
            {
                continue;
            }

            // Die WinGet-Zusammenfassung beendet
            // die Haupttabelle.
            //
            // Zusätzliche Paketgruppen nach dieser
            // Zusammenfassung gehören nicht mehr
            // zur normalen Updateliste.
            if (TryReadReportedUpdateCount(
                    line,
                    out var count))
            {
                reportedUpdateCount = count;
                summaryFound = true;
                break;
            }

            // Anders als früher wird KEINE
            // nicht erkennbare Tabellenzeile
            // stillschweigend übersprungen.
            if (!TryCreateUpdateFromTableRow(
                    line,
                    tableLayout,
                    out var update))
            {
                return ParseFailure(
                    "Mindestens eine Tabellenzeile "
                    + "konnte nicht vollständig oder "
                    + "eindeutig ausgewertet werden: "
                    + LimitTechnicalText(line, 250));
            }

            // Ein Paket darf nicht mehrfach
            // unter derselben Kennung auftreten.
            //
            // Andernfalls wäre die spätere
            // Update-Auswahl möglicherweise
            // mehrdeutig.
            if (!packageIds.Add(update.PackageId))
            {
                return ParseFailure(
                    "Die Paketkennung "
                    + update.PackageId
                    + " kommt in der WinGet-Tabelle "
                    + "mehrfach vor.");
            }

            updates.Add(update);
        }

        // -------------------------------------------------
        // Vollständigkeit nachweisen
        // -------------------------------------------------

        if (!summaryFound
            || !reportedUpdateCount.HasValue)
        {
            return ParseFailure(
                "Die Update-Tabelle enthält keine "
                + "eindeutig erkennbare WinGet-"
                + "Zusammenfassung mit Gesamtzahl. "
                + "Eine vollständige Auswertung "
                + "kann deshalb nicht bestätigt werden.");
        }

        if (reportedUpdateCount.Value != updates.Count)
        {
            return ParseFailure(
                "WinGet meldet "
                + reportedUpdateCount.Value
                + " Aktualisierungen, es konnten "
                + "jedoch nur "
                + updates.Count
                + " vollständige Tabelleneinträge "
                + "ausgewertet werden.");
        }

        return new ProgramUpdateParseResult
        {
            IsRecognized = true,
            Updates = updates,
            ReportedUpdateCount = reportedUpdateCount
        };
    }

    // =====================================================
    // SPALTENSTRUKTUR
    // =====================================================

    private static int FindTableSeparatorLine(
        IReadOnlyList<string> lines,
        out WingetTableLayout? tableLayout)
    {
        tableLayout = null;

        for (var index = 1;
             index < lines.Count;
             index++)
        {
            var trimmedLine = lines[index].Trim();

            if (trimmedLine.Length < 10)
            {
                continue;
            }

            // Eine Tabellen-Trennlinie besteht
            // ausschließlich aus Bindestrichen.
            if (!trimmedLine.All(
                character => character == '-'))
            {
                continue;
            }

            // Wir akzeptieren die Trennlinie nur,
            // wenn die darüberstehende Kopfzeile
            // eine eindeutig bekannte Struktur hat.
            if (!TryCreateTableLayout(
                    lines[index - 1],
                    out var detectedLayout))
            {
                continue;
            }

            tableLayout = detectedLayout;
            return index;
        }

        return -1;
    }

    private static bool TryCreateTableLayout(
        string headerLine,
        out WingetTableLayout? tableLayout)
    {
        tableLayout = null;

        var headerMatches =
            HeaderColumnRegex
                .Matches(headerLine)
                .Cast<Match>()
                .ToList();

        // Unterstützt werden vier Spalten ohne
        // Quellenangabe oder fünf mit Quelle.
        //
        // Unbekannte Zusatzspalten führen bewusst
        // nicht zu geratenen Zuordnungen.
        if (headerMatches.Count is not (4 or 5))
        {
            return false;
        }

        var names =
            headerMatches
                .Select(match => match.Value.Trim())
                .ToList();

        if (!IsColumnName(
                names[0],
                "Name",
                "Paketname")
            || !IsColumnName(
                names[1],
                "Id",
                "ID",
                "Paket-ID")
            || !IsColumnName(
                names[2],
                "Version",
                "Installed",
                "Installiert")
            || !IsColumnName(
                names[3],
                "Available",
                "Available Version",
                "Verfügbar",
                "Verfügbare Version"))
        {
            return false;
        }

        var sourceColumnIndex = -1;

        if (names.Count == 5)
        {
            if (!IsColumnName(
                    names[4],
                    "Source",
                    "Quelle"))
            {
                return false;
            }

            sourceColumnIndex = 4;
        }

        tableLayout = new WingetTableLayout(
            headerMatches
                .Select(match => match.Index)
                .ToList(),
            sourceColumnIndex);

        return true;
    }

    private static bool IsColumnName(
        string name,
        params string[] acceptedNames)
    {
        return acceptedNames.Any(
            acceptedName =>
                string.Equals(
                    name,
                    acceptedName,
                    StringComparison.OrdinalIgnoreCase));
    }

    // =====================================================
    // TABELLENZEILEN
    // =====================================================

    private static bool TryCreateUpdateFromTableRow(
        string line,
        WingetTableLayout layout,
        out AvailableProgramUpdate update)
    {
        update = new AvailableProgramUpdate();

        var values =
            ReadColumns(
                line,
                layout.ColumnStarts);

        if (values.Count < 4)
        {
            return false;
        }

        var name = values[0];

        var packageId = values[1];

        var installedVersion = values[2];

        var availableVersion = values[3];

        if (string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(packageId)
            || string.IsNullOrWhiteSpace(installedVersion)
            || string.IsNullOrWhiteSpace(availableVersion))
        {
            return false;
        }

        if (!IsPlausiblePackageIdentifier(packageId))
        {
            return false;
        }

        // Abgeschnittene Versionsnummern können
        // keine zuverlässige Updateentscheidung
        // ermöglichen.
        if (HasTruncationMarker(installedVersion)
            || HasTruncationMarker(availableVersion))
        {
            return false;
        }

        // Die Versionsspalten dürfen keine
        // zusätzlichen, durch falsche Spalten-
        // positionen übernommenen Leerzeichen
        // enthalten.
        if (installedVersion.Any(char.IsWhiteSpace)
            || availableVersion.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (layout.SourceColumnIndex >= 0)
        {
            if (layout.SourceColumnIndex >= values.Count)
            {
                return false;
            }

            var source =
                values[layout.SourceColumnIndex];

            // Die Analyse ist auf die öffentliche
            // WinGet-Quelle eingeschränkt.
            //
            // Eine andere oder fehlende Quelle wird
            // nicht stillschweigend übernommen.
            if (!string.Equals(
                    source,
                    WingetSourceName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        update = new AvailableProgramUpdate
        {
            Name = name,
            PackageId = packageId,
            InstalledVersion = installedVersion,
            AvailableVersion = availableVersion,
            Source = WingetSourceName
        };

        return true;
    }

    private static bool IsPlausiblePackageIdentifier(
        string packageId)
    {
        if (string.IsNullOrWhiteSpace(packageId))
        {
            return false;
        }

        if (!string.Equals(
                packageId,
                packageId.Trim(),
                StringComparison.Ordinal))
        {
            return false;
        }

        if (packageId.Any(
                character =>
                    char.IsWhiteSpace(character)
                    || char.IsControl(character)))
        {
            return false;
        }

        // Ein durch die Konsolenbreite abgeschnittener
        // Paketname ist unschön, aber die Paketkennung
        // muss zwingend vollständig sein.
        if (HasTruncationMarker(packageId))
        {
            return false;
        }

        return true;
    }

    private static bool HasTruncationMarker(
        string value)
    {
        return value.Contains(
                   '…')
               || value.EndsWith(
                    "...",
                    StringComparison.Ordinal);
    }

    private static List<string> ReadColumns(
        string line,
        IReadOnlyList<int> columnStarts)
    {
        var values = new List<string>();

        for (var columnIndex = 0;
             columnIndex < columnStarts.Count;
             columnIndex++)
        {
            var start = columnStarts[columnIndex];

            if (start >= line.Length)
            {
                values.Add(string.Empty);
                continue;
            }

            var end =
                columnIndex + 1 < columnStarts.Count
                    ? Math.Min(
                        columnStarts[columnIndex + 1],
                        line.Length)
                    : line.Length;

            var length =
                Math.Max(0, end - start);

            values.Add(
                line.Substring(
                        start,
                        length)
                    .Trim());
        }

        return values;
    }

    // =====================================================
    // ZUSAMMENFASSUNGEN UND NULLERGEBNISSE
    // =====================================================

    private static bool TryReadReportedUpdateCount(
        string line,
        out int count)
    {
        count = 0;

        var match =
            ReportedUpdateCountRegex.Match(line);

        if (!match.Success)
        {
            return false;
        }

        return int.TryParse(
            match.Groups["count"].Value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out count);
    }

    private static int? TryReadReportedUpdateCount(
        string output)
    {
        var match =
            ReportedUpdateCountRegex.Match(output);

        if (!match.Success)
        {
            return null;
        }

        return int.TryParse(
            match.Groups["count"].Value,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var count)
            ? count
            : null;
    }

    private static bool ContainsNoUpdatesMessage(string output) => CheckMessages(output);

    private static bool IsProgressLine(string line)
    {
        var trimmedLine = line.Trim();

        if (trimmedLine.Length == 0)
        {
            return true;
        }

        return trimmedLine.All(
            character =>
                character is '-'
                    or '\\'
                    or '|'
                    or '/'
                    or '█'
                    or '▒'
                    or '░'
                    or ' ');
    }

    private static ProgramUpdateParseResult ParseFailure(
        string reason)
    {
        return new ProgramUpdateParseResult
        {
            IsRecognized = false,
            FailureReason = reason
        };
    }

    // =====================================================
    // FEHLER- UND ERFOLGSMELDUNGEN
    // =====================================================

    private static string BuildUnavailableDetails(
        WingetExecutionResult result)
    {
        var details =
            "WinGet ist für den aktuell angemeldeten "
            + "Windows-Benutzer nicht verfügbar. "
            + "Möglicherweise ist der Windows-Paketmanager "
            + "nicht installiert oder noch nicht für "
            + "dieses Benutzerkonto registriert.";

        if (!string.IsNullOrWhiteSpace(
                result.ErrorMessage))
        {
            details +=
                " Technische Details: "
                + LimitTechnicalText(
                    result.ErrorMessage);
        }

        return details;
    }

    /// <summary>
    /// Erstellt eine nachvollziehbare Diagnose für
    /// fehlgeschlagene WinGet-Aufrufe.
    ///
    /// Rückgabecode, Standardfehler und Standardausgabe
    /// werden getrennt dokumentiert. Beide Ausgaben
    /// werden aus Platzgründen begrenzt.
    ///
    /// Ein Fehler wird dadurch nicht zu einem
    /// erfolgreichen Analyseergebnis umgedeutet.
    /// </summary>
    private static string BuildFailureDetails(
        string summary,
        WingetExecutionResult result)
    {
        var details = new List<string>();

        if (!string.IsNullOrWhiteSpace(summary))
        {
            details.Add(summary.Trim());
        }

        if (result.ExitCode.HasValue)
        {
            var exitCode = result.ExitCode.Value;

            var unsignedExitCode =
                unchecked((uint)exitCode);

            details.Add(
                "WinGet-Rückgabecode: "
                + exitCode.ToString(
                    CultureInfo.InvariantCulture)
                + " (0x"
                + unsignedExitCode.ToString(
                    "X8",
                    CultureInfo.InvariantCulture)
                + ").");

            if (unsignedExitCode ==
                WingetNoApplicableUpdateCode)
            {
                details.Add(
                    "WinGet meldete den Rückgabecode "
                    + "für eine nicht anwendbare "
                    + "Aktualisierung. Daraus allein "
                    + "lässt sich kein vollständig "
                    + "erfolgreicher Update-Scan "
                    + "mit null verfügbaren "
                    + "Aktualisierungen ableiten.");
            }
        }

        if (!string.IsNullOrWhiteSpace(
                result.ErrorMessage))
        {
            details.Add(
                "Prozessfehler: "
                + LimitTechnicalText(
                    result.ErrorMessage));
        }

        if (!string.IsNullOrWhiteSpace(
                result.StandardError))
        {
            details.Add(
                "WinGet-Fehlerausgabe: "
                + LimitTechnicalText(
                    CleanOutput(
                        result.StandardError)));
        }

        if (!string.IsNullOrWhiteSpace(
                result.StandardOutput))
        {
            details.Add(
                "WinGet-Standardausgabe: "
                + LimitTechnicalText(
                    CleanOutput(
                        result.StandardOutput)));
        }

        return string.Join(" ", details);
    }

    // =====================================================
    // HINWEISE AUF UNBEKANNTE VERSIONEN
    // =====================================================

    private static string BuildSuccessDetails(
        int availableUpdateCount,
        bool isResultTruncated,
        bool hasUnknownVersionPackagesNotice)
    {
        var details = availableUpdateCount switch
        {
            0 =>
                "WinGet hat in der öffentlichen "
                + "WinGet-Quelle keine verfügbaren "
                + "Aktualisierungen für erkannte "
                + "Programme gemeldet.",

            1 =>
                "WinGet hat in der öffentlichen "
                + "WinGet-Quelle eine verfügbare "
                + "Programmaktualisierung erkannt.",

            _ =>
                "WinGet hat in der öffentlichen "
                + "WinGet-Quelle "
                + availableUpdateCount
                + " verfügbare Programmaktualisierungen "
                + "erkannt."
        };

        if (isResultTruncated)
        {
            details +=
                " Aus Speicher- und Darstellungsgründen "
                + "werden nur die ersten "
                + MaximumStoredUpdates
                + " Einträge dauerhaft gespeichert.";
        }

        if (hasUnknownVersionPackagesNotice)
        {
            details +=
                " Zusätzlich hat WinGet auf Programme "
                + "mit nicht ermittelbaren Versionsnummern "
                + "hingewiesen. Diese wurden nicht als "
                + "bestätigte Aktualisierungen mitgezählt. "
                + "Ob für sie Updates nötig sind, konnte "
                + "dabei nicht zuverlässig bewertet werden.";
        }

        return details;
    }

    private static bool HasUnknownVersionPackagesNotice(
        string output)
    {
        var normalized = CleanOutput(output);

        // WinGet ergänzt die normale Update-Liste
        // gegebenenfalls um einen Hinweis auf
        // Pakete mit unbekannten Versionsständen.
        //
        // Das Merkmal --include-unknown dient
        // zusammen mit der sprachlichen Aussage
        // zur vorsichtigen Identifikation.
        //
        // Es handelt sich um einen Hinweis auf
        // eine Analysegrenze, nicht um einen
        // zusätzlich bestätigten Updatebedarf.
        return normalized.Contains(
                   "--include-unknown",
                   StringComparison.OrdinalIgnoreCase)
               && (normalized.Contains(
                       "Versionsnummern",
                       StringComparison.OrdinalIgnoreCase)
                   || normalized.Contains(
                       "unknown",
                       StringComparison.OrdinalIgnoreCase));
    }

    // =====================================================
    // TEXTBEREINIGUNG
    // =====================================================

    private static string CleanOutput(string output)
    {
        var withoutNullCharacters =
            (output ?? string.Empty)
                .Replace(
                    "\0",
                    string.Empty,
                    StringComparison.Ordinal);

        var withoutAnsiSequences =
            AnsiEscapeSequenceRegex.Replace(
                withoutNullCharacters,
                string.Empty);

        // WinGet verwendet teilweise Wagenrückläufe
        // für Fortschrittsanzeigen.
        //
        // Wir behandeln sie als eigene Zeilen,
        // damit sie nicht unbemerkt mit Paketdaten
        // verschmelzen.
        return withoutAnsiSequences
            .Replace(
                "\r\n",
                "\n",
                StringComparison.Ordinal)
            .Replace(
                '\r',
                '\n')
            .Replace(
                "\b",
                string.Empty,
                StringComparison.Ordinal);
    }

    private static string LimitTechnicalText(
        string text,
        int maximumLength = 1000)
    {
        var normalized =
            (text ?? string.Empty).Trim();

        if (normalized.Length <= maximumLength)
        {
            return normalized;
        }

        return normalized[..maximumLength] + " …";
    }

    private static void TryTerminateProcess(
        Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
        }
        catch
        {
            // Ein fehlgeschlagener Prozessabbruch
            // darf die Fehlerbehandlung nicht ersetzen.
        }
    }

    // =====================================================
    // INTERNE ERGEBNISMODELLE
    // =====================================================

    private sealed class WingetExecutionResult
    {
        public bool WasStarted { get; init; }

        public bool TimedOut { get; init; }

        public int? ExitCode { get; init; }

        public string StandardOutput { get; init; } =
            string.Empty;

        public string StandardError { get; init; } =
            string.Empty;

        public string ErrorMessage { get; init; } =
            string.Empty;
    }

    private sealed class WingetTableLayout
    {
        public WingetTableLayout(
            IReadOnlyList<int> columnStarts,
            int sourceColumnIndex)
        {
            ColumnStarts = columnStarts;
            SourceColumnIndex = sourceColumnIndex;
        }

        public IReadOnlyList<int> ColumnStarts { get; }

        public int SourceColumnIndex { get; }
    }

    private sealed class ProgramUpdateParseResult
    {
        public bool IsRecognized { get; init; }

        public List<AvailableProgramUpdate> Updates
        {
            get;
            init;
        } = new();

        public int? ReportedUpdateCount { get; init; }

        public string FailureReason { get; init; } =
            string.Empty;
    }
}
