# Letzte Abnahme vor dem Freeze (23.12.2026)

Entwicklungsumfang: Programmupdates, Hardwaregesundheit und die beiden blockierenden Dialoge. Keine neue App-Funktion außerhalb dieses Auftrags. App-Version 1.0.1 bleibt, neue Eingangsscans verwenden Bewertungsmodell V6.

## Umsetzung und Grenzen

- Der Bericht vom 21.12. zeigte trotz vier erfolgreicher WinGet-Einzelaufrufe weiterhin Windows-Terminal 1.25.3131.0 → 1.25.3521.0. Bei einem vollständigen WinGet-Suchlauf mit diesem stabilen Paket prüft die Anwendung deshalb zusätzlich lesend die registrierte AppX-Paketversion des aktuellen Windows-Benutzers (eindeutige Paketfamilie). Nur ein eindeutiger vierteiliger Versionsstand auf oder über dem angebotenen Ziel bereinigt den widersprüchlichen Befund. Originalangebot und registrierte Version stehen in den Analysedetails. Preview, unbekannte/mehrdeutige Versionen, fehlgeschlagene Registrierungsauskunft und höhere Zielversionen werden nicht als erledigt behandelt. Ein früherer Exitcode 0 bleibt kein Versionsnachweis. Ein anderer Quellenkonflikt bleibt sichtbar; manuelle Nachweise werden nicht mit technischen Scanergebnissen gleichgesetzt.
- Eine zuverlässige Zwischenprüfung ohne offenen Updatebedarf schließt die offene Programmupdate-Aufgabe automatisch. Neue oder unzuverlässige Befunde öffnen eine zuvor automatisch geschlossene Aufgabe erneut. Eingangsscan, Aktionsprotokolle und manuelle Entscheidungen bleiben erhalten. Zwischenprüfung und automatische Statusänderung werden im selben Speichervorgang übernommen; bei einem Speicherfehler wird der vorherige Stand wiederhergestellt.
- V6: Datenträgerzustand weiterhin Gewicht 35, zusätzlich Empfehlung bei gemeldetem Verschleiß ab 80 %, Warnung ab 100 %. Nicht korrigierbare Fehler-/Medienfehlerzähler erzeugen einen moderaten Prüfbedarf, keinen nachgewiesenen aktuellen Defekt. SMART-Ausfallprognose / kritische NVMe-Warnung begrenzen weiterhin auf 30 Punkte. Die zusammengehörenden Speicherbefunde teilen eine Ursachengruppe, statt mehrfach abzuziehen. Keine Abwertung allein für Alter, RAM-Kapazität, HDD, Betriebsstunden oder Schreibmenge.
- Akku (Gewicht 20, nur bei messbarem Akku): unter 80 % der Nennkapazität Empfehlung, unter 60 % Warnung. Hardwareereignisse (Gewicht 20, wenn Protokoll auswertbar): aktuelle WHEA-Ereignisse mit Prozessorbezug und Speicherdiagnosefehler fließen ein, generische Ereignisse und Displaytreiber bleiben Hinweise. Kein Defektnachweis aus dem Ereignis allein. Andere bisherige Gewichte bleiben bestehen; nur verfügbare Bereiche werden normiert. Diese Schwellen sind Bewertungsentscheidungen, keine Herstellergarantie oder Lebensdauerprognose.
- Fehlende Messwerte werden nicht als Fehler gewertet und in der Abdeckung ausgewiesen. Bei nicht ausreichend belastbarem Laufwerkszustand gibt es weiterhin keinen Gesamtwert. Änderungen der abgedeckten Laufwerke/Sensoren, Akku- oder Protokollabdeckung verhindern einen direkten V6-Scorevergleich. V2–V5-Bestandsvorgänge behalten ihr bisheriges Bewertungsmodell; alte gespeicherte Berichte werden nicht neu bewertet.
- Bereinigung: kompletter Inhaltsbereich scrollbar statt zusammengedrückter Kategorieauswahl; Aktionsleiste bleibt außerhalb, Buttons können umbrechen. Abschlussdialog: Terminauswahl untereinander, Kalender-Buttonstil lokal begrenzt, flexible Textspalten und umbruchfähige Aktionsleiste.

## Korrekturen nach dem Praxistest vom 23.12.

- Bei monatlichen Windows-Updates mit eindeutiger KB und Zielbuild prüft die App zusätzlich die installierte Revision (UBR). Voraussetzung sind derselbe Build, eine erreichte Zielrevision und ein vollständig gelesener Verlauf mit erfolgreicher nachfolgender Onlinesuche ohne passenden offenen Eintrag. Der technische Anhang nennt den Nachweis. Das ursprüngliche Fehlerereignis bleibt gespeichert.
- WinGet erkennt weitere deutsche und englische Ausgabeformen. Bei fehlender belastbarer Analyse steht in der Vorschau und im PDF für den jeweiligen Scan „k. A.“. Die Diagnose im Anhang enthält bei Verfügbarkeit den Rückgabecode. Für eine genauere Analyse die vollständigen lokalen Analysedetails prüfen.
- Bei fehlenden Laufwerksdaten fragt die App über Windows PowerShell die Zuverlässigkeitszähler der physischen Laufwerke ab. Leere Felder bleiben unbekannt. Die NVMe-Abfrage versucht zusätzlich den Controller. Temperatur und Ladezyklen sind reine Informationen.
- Bei identischen Kapazitätswerten wird bei einem einzelnen Akku der Windows-Kapazitätsverlauf per powercfg geprüft. Die temporäre XML-Datei wird anschließend gelöscht. Ohne belastbare Referenz bleiben die Rohwerte sichtbar, der Prozentwert entfällt und die Bewertung hat eingeschränkte Datenqualität.
- Der separate Dialog „Nächsten Checkup-Termin auswählen“ ist vergrößerbar und scrollbar. Bei kleiner Fensterhöhe „12 Monate nach Kontrollscan“, ungültiges Datum, Fehlermeldung, Übernehmen und Abbrechen prüfen.

## Gebündelter Windows-Praxistest

App schließen und main in GitHub Desktop aktualisieren. Im Repository zuerst den Debug-Testrunner ausführen.

~~~powershell
dotnet run --project ".\src\WeberIT.Checkup.App\WeberIT.Checkup.SandboxTestRunner\WeberIT.Checkup.SandboxTestRunner.csproj" --configuration Debug
~~~

Nach erfolgreichem Test die Release-App in einer administrativen PowerShell starten.

~~~powershell
dotnet run --project ".\src\WeberIT.Checkup.App\WeberIT.Checkup.App\WeberIT.Checkup.App.csproj" --configuration Release
~~~

1. Frischen V6-Checkup anlegen und Hardwarewert prüfen: gesunde Hardware ohne Kapazitäts-/Altersabzug; bereitgestellte SMART-, NVMe-, Akku- und Ereignisdaten mit Bewertung/Abdeckung vergleichen. Fehlende Sensorwerte nicht künstlich erzeugen.
2. Programmupdates: sofern Terminal weiterhin angeboten wird, erst Zwischenprüfung ausführen, nicht nochmals installieren. Analysedetails zur registrierten Version prüfen. Bei Ziel oder höher darf das Paket nicht mehr offen sein; sonst bleibt es offen. Wenn kein Paket mehr offen ist, muss der Aufgabenstatus automatisch abgeschlossen sein; nach Wiederöffnung der App ebenfalls. Ein noch offenes oder ungeklärtes Paket darf nicht als erledigt gelten.
3. Bereinigungskategorie-Auswahl und Abschlussdialog bei normaler sowie hoher DPI-Skalierung und kleinerem Fenster prüfen. Alle Kategorien, Kontrollmessung, Kalendernavigation, Datum, Schließen und Speichern müssen erreichbar sein.
4. V6-Kundencheckup abschließen, PDF und Historie überprüfen; separat einen alten V4/V5-Bericht erneut ausgeben. Bewertungsmodell und gespeicherte Werte müssen bestehen bleiben. Keine echte Bereinigung oder Installation allein für Layouttests erforderlich.

Abweichungen gesammelt als Soll/Ist mit ggf. anonymisiertem Screenshot melden. Wenn die vier Punkte passen: Abnahme und Freeze, keine Erweiterungsrunde.

## Technische Prüfung

.NET SDK 10.0.101 unter Linux mit Windows-Targeting. Debug und Release wurden erfolgreich gebaut. Im Debug-Build bleiben vier bekannte CS8602-Warnstellen, die jeweils zweimal ausgegeben werden. Release ist warnungsfrei. 333 Prüfungen in 24 Suiten wurden direkt aus der Debug-Assembly erfolgreich ausgeführt.

Sieben weitere Suiten benötigen Windows für Dateisystemtests. Der PDF-Renderingtest benötigt die WPF-Komponente PresentationCore. Vollständigen SandboxTestRunner, Windows-Sensordaten, Updateergebnisse, Dialogbedienung und PDF unter Windows prüfen. Freeze erst nach der praktischen Abnahme.
