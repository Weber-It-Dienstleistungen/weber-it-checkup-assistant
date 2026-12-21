# Checkup Assistant – Windows-Abnahme vom 21.12.2026

Stand nach 2f64f29 und 5c5088d. Die praktische Freigabe steht aus. Die App-Version bleibt 1.0.1. Bewertungsmodell V5 und Vergleichsmodell V4 haben eigene Versionsnummern.

## Einmal vorbereiten

Die App schließen, in GitHub Desktop main aktualisieren und eine normale PowerShell im Repository öffnen. Die Befehle der Reihe nach in derselben Sitzung ausführen. Bei Fehlern anhalten. Die folgenden beiden Testordner erhalten eigene Datenbanken. Systemaktionen wie echte Installationen, Bereinigungen oder Neustarts würden trotzdem den Windows-Rechner betreffen. Für diese Abnahme genügt ein Durchlauf ohne solche Aktionen.

**1. Sandbox ohne Administratorrechte**

~~~powershell
dotnet run --project ".\src\WeberIT.Checkup.App\WeberIT.Checkup.SandboxTestRunner\WeberIT.Checkup.SandboxTestRunner.csproj" --configuration Debug
~~~

Erwartet werden alle 26 Testblöcke bis „ALLE TESTBLÖCKE BESTANDEN“. Block 24 rendert ein synthetisches PDF im Arbeitsspeicher, 25 prüft Hardware und Messwertverlust, 26 den Vergleich. Die vier bekannten CS8602-Stellen im Debug-Testcode können mehrfach erscheinen.

**2. Release bauen und getrennte Testordner anlegen**

~~~powershell
$projekt = ".\src\WeberIT.Checkup.App\WeberIT.Checkup.App"; dotnet build "$projekt\WeberIT.Checkup.App.csproj" --configuration Release; if ($LASTEXITCODE -ne 0) { throw "Build fehlgeschlagen" }
~~~

~~~powershell
$testroot = Join-Path $env:LOCALAPPDATA ("Checkup-Test-" + [guid]::NewGuid().ToString("N")); & { $ErrorActionPreference = 'Stop'; if (Get-Process -Name 'WeberIT.Checkup.App' -ErrorAction SilentlyContinue) { throw 'App zuerst schließen' }; $quelle = "$projekt\bin\Release\net10.0-windows"; if (!(Test-Path "$quelle\Data\weber-it-checkup.db")) { throw 'Release-Datenbank fehlt' }; New-Item -ItemType Directory -Path $testroot | Out-Null; Copy-Item -LiteralPath $quelle -Destination "$testroot\Bestand" -Recurse; New-Item -ItemType Directory -Path "$testroot\Neu" | Out-Null; Get-ChildItem -LiteralPath $quelle -Force | Where-Object Name -ne 'Data' | Copy-Item -Destination "$testroot\Neu" -Recurse }
~~~

**3. Bestehenden V4-Entwurf in der Kopie prüfen**

~~~powershell
Start-Process "$testroot\Bestand\WeberIT.Checkup.App.exe" -Verb RunAs
~~~

- Entwurf öffnen. Eingangs- und Abschlussdaten, Technikerangaben, frühere Befunde und Bewertung müssen erhalten sein. Die alte Vergleichsansicht darf keine Messwerte nachträglich erfinden.
- In der Historie den früheren Kundenbericht erneut erzeugen und unter neuem Namen speichern. Werte, Status und Seitenumbrüche prüfen. Die Schutzfunktionen sollen auf keiner Seite allein stehen. Der Anhang beginnt auf einer eigenen Seite. Eine feste Seitenzahl ist kein Abnahmekriterium.
- Den Testbestand wie echte Kundendaten behandeln. Die Anwendung wieder schließen.

**4. V5 mit leerer Testdatenbank starten**

~~~powershell
Start-Process "$testroot\Neu\WeberIT.Checkup.App.exe" -Verb RunAs
~~~

Einen Testkunden und einen neuen Checkup mit frischem Scan anlegen. Wenn bereits vor der Erfassung Kundendaten sichtbar sind, zuerst den gestarteten Pfad prüfen.

## Prüfliste für einen Durchlauf

| Prüfung | Erwartung |
| --- | --- |
| Versionsanzeige | Hauptfenster 1.0.1, neuer Eingangsscan Bewertungsmodell 5. |
| Fenster | Bei 100 %, 125 %, 150 % und soweit verfügbar 200 % normal und maximiert prüfen. Nach Monitorwechsel müssen Schließen, Entwurf speichern und Aktionsplan erreichbar bleiben. Bei kleinem Bildschirm besonders die untere Leiste über der Taskleiste prüfen. |
| WinGet | Manuelle Programmauswahl und Markierung im dunklen Design lesbar. Keine Version für den Test erfinden. Bei verlässlichen Scans mit z. B. drei und zwei Paketen bleiben zwei offen. Das gemeinsame Ergebnis darf eine Teilverbesserung anzeigen. |
| Speicher | Zuordnung von Modell und Firmware pro Laufwerk prüfen. Fehlende Sensorwerte erscheinen als k. A. oder nicht auswertbar. Kein pauschaler Abzug für HDD, Kapazität, Betriebsstunden oder Schreibmenge. RAM- und SSD-Aufrüstung sind optional und brauchen keine Risikoakzeptanz. |
| Akku und Ereignisse | Bei vorhandenen Kapazitäten Verhältnis nachrechnen. Ohne Akku kein Mangel. Fehlende Protokollrechte und ein leeres ausgewertetes Protokoll unterscheiden. Keine Hardwarefehler provozieren. |
| Abschlusskontrolle | Vorher- und Nachherwerte, offene Befunde, Maßnahmen und Kontrollzähler getrennt betrachten. Bei Messwertverlust darf eine Warnung nicht als behoben gelten. Windows-Updateverlauf und aktuell ausstehende Updates bleiben getrennt. |
| Entwurf und Historie | Angaben eintragen, Entwurf speichern, schließen, dieselbe Testkopie neu öffnen. Nach Prüfung ausschließlich den Testfall abschließen. PDF neu und aus der Historie erzeugen. Status, Messwerte, Zeitpunkte und optionale Hinweise vergleichen. |
| PDF | Kundenabschnitt auf lesbare Empfehlungen und Umbrüche prüfen. Im Anhang Laufwerksdaten, Akku, Protokoll, beide Messzeitpunkte und Hinweise zur Vergleichbarkeit kontrollieren. Auf abgeschnittene Zeilen und allein stehende Überschriften achten. |

Bei Abweichungen genügen Testschritt, Soll/Ist und möglichst ein anonymisierter Ausschnitt. Bei Layoutproblemen zusätzlich Auflösung und Skalierung angeben. Die ursprüngliche Release-Datenbank bleibt im ursprünglichen Data-Ordner. Testdatenbanken nicht zurückkopieren.

## Bewertungsentscheidungen und Grenzen

- V4 bewertete die RAM-Empfehlung mit 80 statt 100 Bereichspunkten. Bei 25 Gewichtspunkten für RAM und insgesamt 85 auswertbaren Gewichtspunkten ergeben sich 94,12 Punkte, auf fünf gerundet 95. Der Test reproduziert auch mit RAM als einzigem Abzug den Wert 95. Das beweist die Ursache im historischen Einzelfall ohne ursprüngliche Einzelbefunde und Entscheidungen nicht.
- V5 behandelt RAM-Kapazität und SSD-Wechsel als optionale Hinweise. Eine ältere TPM-Version bleibt sichtbar und kostet keine Hardwarepunkte. Bestehende V2-, V3- und V4-Checkups verwenden bei der Abschlussbewertung ihr Eingangsmodell.
- Windows-Laufwerkszustand, SMART-Ausfallprognose und NVMe-Warnungen werden getrennt angezeigt. Kritische Speicherbefunde begrenzen den Score auf 30. Ab 100 % gemeldetem Verschleiß erscheint eine Warnung. Das ist keine Restlebensdauerprognose. Historische Fehlerzähler geben einen Prüfhinweis ohne Punktabzug. Ohne belastbaren Laufwerkszustand gibt es keinen Hardware-Gesamtwert.
- ATA 05, C5 und C6 werden bei gültiger Prüfsumme als herstellerspezifische Rohbytes ausgewiesen. Eine verlässliche herstellerübergreifende Sektoranzahl ist damit nicht ermittelt. Es gibt keine zusätzliche Fremdsoftware. RAID, USB, Treiber und Zugriffsrechte können Messwerte begrenzen. Temperaturen beziehen sich auf Laufwerke.
- Akkukapazität und Ereignisse beeinflussen den Score nicht. Der Scan gruppiert bis zu 500 passende Ereignisse aus 30 Tagen. Ein Fehler oder eine wiederholte Warnung mit letztem Eintrag innerhalb von sieben Tagen erzeugt einen Prüfhinweis. Prozessorbezug, Speicherdiagnose und Anzeigetreiber liefern Anhaltspunkte, keine Bauteildiagnose.
- Bei Änderungen der Laufwerks- oder Sensorabdeckung entfällt der direkte Hardware-Scorevergleich vorsorglich. Ein Wechsel kann auch durch eine geänderte Treiberauskunft entstehen.
- Linux-Crossbuild mit .NET 10 erfolgreich. 253 Prüfungen in 21 ausgewählten Testsuiten einschließlich elf PDF-Logiktests bestanden. Der vollständige Windows-Runner hat einen anderen Testumfang. WPF, echte Treiberdaten, PDF-Rendering und der reale Seitenumbruch bleiben unter Windows zu prüfen. Erst nach dieser Abnahme den Stand einfrieren.
