# Kontrollzähler und Windows-Updateverlauf

Arbeitspaket 2 auf Basis von b336f66, 21.12.2026

## Kontrollbedarf

Eine erfolgreiche Aktion kann bis zur nächsten passenden Prüfung den Zähler
erhöhen. Gezählt werden Aufgaben. Mehrere Aktionen derselben Aufgabe zählen
zusammen höchstens einmal. Die Zuordnung wird beim Laden erneut aus den
gespeicherten Nachweisen abgeleitet. Sie verändert weder den Eingangsbefund
noch den Aufgabenstatus oder das Aktionsprotokoll.

- Bei Programmupdates prüft die Arbeitsliste die jüngste WinGet-Zwischenprüfung
  des Vorgangs. Nur ein vollständiger, erfolgreicher Scan nach der Aktion deckt
  eine manuelle Versionsbestätigung oder eine WinGet-Installation ab.
  Ein weiter gemeldetes Update bleibt fachlich offen.
- Der gespeicherte Abschlussvergleich muss zum Vorgang, zum Prüfzeitraum,
  zur Aufgabe und zur Aktion passen. Der Bereich muss auswertbar sein.
  Neue Vergleiche speichern den Beginn der Kontrolle. Bei alten Entwürfen
  dient das Datum des Nachher-Scans als verfügbare Zeitgrenze.
- Weitere Aktionen und nicht auswertbare Bereiche können weiter im Zähler
  erscheinen. Beim Verwerfen des Entwurfs entfällt dessen Nachweis.

## Windows-Updateverlauf

Die Auswertung berücksichtigt weiterhin höchstens 100 Verlaufseinträge,
Fehler der letzten 30 Tage und maximal fünf offene Einträge in der Anzeige.
Ein späterer Installationserfolg erfordert dieselbe Update-ID und mindestens
dieselbe Revision. Für einen direkten Ersatz muss Windows die fehlgeschlagene
ID in SupersededUpdateIDs eines später erfolgreich installierten Updates
ausweisen. Die Abfrage nutzt ausschließlich den lokalen WUA-Cache und prüft
den installierten Stand der konkreten Revision. Wartezeit maximal fünf Sekunden.
Bei fehlenden Daten, Zeitüberschreitung oder nur indirekter Ersetzung bleibt
der Fehler ungeklärt. Ein leerer aktueller Onlinebefund genügt nicht.

Nachgewiesene spätere Erfolge bleiben mit dem ursprünglichen Fehler unter
ResolvedHistoryFailures im neuen Scan gespeichert. Die Bewertungsgewichte
bleiben unverändert. Archivierte Scans werden nicht neu bewertet.

## Prüfung und ausstehende Abnahme

Debug und Release unter Linux mit Windows-Targeting gebaut. 159 erfolgreich
ausgeführte Modell- und Servicetests aus zwölf Blöcken, darunter zwölf neue
Zählertests und zehn neue Verlaufstests. Die vier bekannten CS8602-Stellen
in den Bereinigungstests bleiben bestehen.

1. Vollständigen SandboxTestRunner unter Windows ohne erhöhte Rechte prüfen
   (223 Tests, 23 Blöcke).
2. Release neu bauen und den laufenden Checkup öffnen. Die bereits kontrollierte
   manuelle G-HUB-Bestätigung darf den Zähler nicht erhöhen. Die übrigen
   Programmupdates bleiben sichtbar.
3. Bei der nächsten Abschlusskontrolle den gespeicherten Entwurf und den
   Zähler vor und nach erneutem Öffnen prüfen. Den Windows-Verlauf anhand
   tatsächlich vorhandener Installationsereignisse abgleichen.
