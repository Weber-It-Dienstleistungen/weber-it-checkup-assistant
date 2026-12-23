# Letzte Abnahme vor dem Freeze (23.12.2026)

Entwicklungsumfang: Programmupdates, Hardwaregesundheit und die beiden blockierenden Dialoge. Keine neue App-Funktion außerhalb dieses Auftrags. App-Version 1.0.1 bleibt, neue Eingangsscans verwenden Bewertungsmodell V6.

## Umsetzung und Grenzen

- Der Bericht vom 21.12. zeigte trotz vier erfolgreicher WinGet-Einzelaufrufe weiterhin Windows-Terminal 1.25.3131.0 → 1.25.3521.0. Bei einem vollständigen WinGet-Suchlauf mit diesem stabilen Paket prüft die Anwendung deshalb zusätzlich lesend die registrierte AppX-Paketversion des aktuellen Windows-Benutzers (eindeutige Paketfamilie). Nur ein eindeutiger vierteiliger Versionsstand auf oder über dem angebotenen Ziel bereinigt den widersprüchlichen Befund. Originalangebot und registrierte Version stehen in den Analysedetails. Preview, unbekannte/mehrdeutige Versionen, fehlgeschlagene Registrierungsauskunft und höhere Zielversionen werden nicht als erledigt behandelt. Ein früherer Exitcode 0 bleibt kein Versionsnachweis. Ein anderer Quellenkonflikt bleibt sichtbar; manuelle Nachweise werden nicht mit technischen Scanergebnissen gleichgesetzt.
- Eine zuverlässige Zwischenprüfung ohne offenen Updatebedarf schließt die offene Programmupdate-Aufgabe automatisch. Neue oder unzuverlässige Befunde öffnen eine zuvor automatisch geschlossene Aufgabe erneut. Eingangsscan, Aktionsprotokolle und manuelle Entscheidungen bleiben erhalten. Zwischenprüfung und automatische Statusänderung werden im selben Speichervorgang übernommen; bei einem Speicherfehler wird der vorherige Stand wiederhergestellt.
- V6: Datenträgerzustand weiterhin Gewicht 35, zusätzlich Empfehlung bei gemeldetem Verschleiß ab 80 %, Warnung ab 100 %. Nicht korrigierbare Fehler-/Medienfehlerzähler erzeugen einen moderaten Prüfbedarf, keinen nachgewiesenen aktuellen Defekt. SMART-Ausfallprognose / kritische NVMe-Warnung begrenzen weiterhin auf 30 Punkte. Die zusammengehörenden Speicherbefunde teilen eine Ursachengruppe, statt mehrfach abzuziehen. Keine Abwertung allein für Alter, RAM-Kapazität, HDD, Betriebsstunden oder Schreibmenge.
- Akku (Gewicht 20, nur bei messbarem Akku): unter 80 % der Nennkapazität Empfehlung, unter 60 % Warnung. Hardwareereignisse (Gewicht 20, wenn Protokoll auswertbar): aktuelle WHEA-Ereignisse mit Prozessorbezug und Speicherdiagnosefehler fließen ein, generische Ereignisse und Displaytreiber bleiben Hinweise. Kein Defektnachweis aus dem Ereignis allein. Andere bisherige Gewichte bleiben bestehen; nur verfügbare Bereiche werden normiert. Diese Schwellen sind Bewertungsentscheidungen, keine Herstellergarantie oder Lebensdauerprognose.
- Fehlende Messwerte werden nicht als Fehler gewertet und in der Abdeckung ausgewiesen. Bei nicht ausreichend belastbarem Laufwerkszustand gibt es weiterhin keinen Gesamtwert. Änderungen der abgedeckten Laufwerke/Sensoren, Akku- oder Protokollabdeckung verhindern einen direkten V6-Scorevergleich. V2–V5-Bestandsvorgänge behalten ihr bisheriges Bewertungsmodell; alte gespeicherte Berichte werden nicht neu bewertet.
- Bereinigung: kompletter Inhaltsbereich scrollbar statt zusammengedrückter Kategorieauswahl; Aktionsleiste bleibt außerhalb, Buttons können umbrechen. Abschlussdialog: Terminauswahl untereinander, Kalender-Buttonstil lokal begrenzt, flexible Textspalten und umbruchfähige Aktionsleiste.

## Gebündelter Windows-Praxistest

App schließen, in GitHub Desktop main beziehen. Normale PowerShell im Repository:

~~~powershell
dotnet run --project ".\src\WeberIT.Checkup.App\WeberIT.Checkup.SandboxTestRunner\WeberIT.Checkup.SandboxTestRunner.csproj" --configuration Debug
if ($LASTEXITCODE -ne 0) { throw "Sandbox-Test fehlgeschlagen" }
dotnet build ".\src\WeberIT.Checkup.App\WeberIT.Checkup.App\WeberIT.Checkup.App.csproj" --configuration Release
if ($LASTEXITCODE -ne 0) { throw "Release-Build fehlgeschlagen" }
~~~

Mit einer separaten Testdatenbank arbeiten bzw. vorhandene Kundendaten vorher sichern. Siehe Kopierverfahren in [abnahme-v5.md](abnahme-v5.md), Schritte 2–4 (neue Scans sind nun V6).

1. Frischen V6-Checkup anlegen und Hardwarewert prüfen: gesunde Hardware ohne Kapazitäts-/Altersabzug; bereitgestellte SMART-, NVMe-, Akku- und Ereignisdaten mit Bewertung/Abdeckung vergleichen. Fehlende Sensorwerte nicht künstlich erzeugen.
2. Programmupdates: sofern Terminal weiterhin angeboten wird, erst Zwischenprüfung ausführen, nicht nochmals installieren. Analysedetails zur registrierten Version prüfen. Bei Ziel oder höher darf das Paket nicht mehr offen sein; sonst bleibt es offen. Wenn kein Paket mehr offen ist, muss der Aufgabenstatus automatisch abgeschlossen sein; nach Wiederöffnung der App ebenfalls. Ein noch offenes oder ungeklärtes Paket darf nicht als erledigt gelten.
3. Bereinigungskategorie-Auswahl und Abschlussdialog bei normaler sowie hoher DPI-Skalierung und kleinerem Fenster prüfen. Alle Kategorien, Kontrollmessung, Kalendernavigation, Datum, Schließen und Speichern müssen erreichbar sein.
4. V6-Kundencheckup abschließen, PDF und Historie überprüfen; separat einen alten V4/V5-Bericht erneut ausgeben. Bewertungsmodell und gespeicherte Werte müssen bestehen bleiben. Keine echte Bereinigung oder Installation allein für Layouttests erforderlich.

Abweichungen gesammelt als Soll/Ist mit ggf. anonymisiertem Screenshot melden. Wenn die vier Punkte passen: Abnahme und Freeze, keine Erweiterungsrunde.

## Technische Prüfung

.NET SDK 10.0.101, Linux mit Windows-Targeting: Debug und Release erfolgreich (Debug: vier bekannte CS8602-Warnstellen, je zweimal ausgegeben; Release: keine Warnungen). 291 automatisierte Prüfungen in 22 Suiten direkt aus der Debug-Assembly erfolgreich, einschließlich 33 Hardware-/Vergleichs- und 16 Versionsnachweistests. Die zusätzliche WPF-PDF-Suite kann unter Linux wegen fehlender PresentationCore-Schrift-/Renderingumgebung nicht vollständig ausgeführt werden. Der vollständige Windows-Sandboxrunner, tatsächliche Terminal-Registrierung, echte Sensordaten, WPF-Bedienung sowie PDF-Rendering bleiben Teil deiner Windows-Abnahme. Kein Freeze vor der praktischen Bestätigung.
