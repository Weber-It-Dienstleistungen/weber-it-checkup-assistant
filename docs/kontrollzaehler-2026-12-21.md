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

## Prüfung und Praxistest

Debug und Release unter Linux mit Windows-Targeting gebaut. 159 erfolgreich
ausgeführte Modell- und Servicetests aus zwölf Blöcken, darunter zwölf neue
Zählertests und zehn neue Verlaufstests. Die vier bekannten CS8602-Stellen
in den Bereinigungstests bleiben bestehen.

### Windows-Praxistest am 21.12.2026

Geprüfter Anwendungsstand `25a535e`. Alle 223 Tests in 23 Blöcken bestanden,
darunter 12 Kontrollzählertests und 10 Tests zum Windows-Updateverlauf.
Der Release-Build war erfolgreich.

Nach der WinGet-Zwischenprüfung stand der Kontrollzähler auf 0. Die manuelle
G-HUB-Bestätigung blieb dokumentiert. Session und Windows-Terminal waren
weiterhin offen. Nach dem Speichern des Abschlussentwurfs und nach dem
Neustart der Anwendung blieb der Zähler jeweils auf 0. Der Übergang von
einem positiven Zähler auf 0 durch die Abschlusskontrolle wurde in diesem
Durchlauf nur automatisiert geprüft.

Die unabhängige Windows-Abfrage ergab ein ausstehendes Defender-Update
(KB2267602). Der Verlauf dokumentierte einen früheren Fehler bei KB5135566
und spätere Erfolge bei KB5143579 und KB5143899. Die lokale Abfrage lieferte
nur KB5143899 ohne ausgewiesene Ersetzungen. Der historische Fehler bleibt
mangels Nachweis ungeklärt. Der positive Ersatzfall wurde nur automatisiert
geprüft.

Der Abschlussentwurf war nach dem Neustart weiterhin vorhanden und bearbeitbar. Arbeitspaket 2 ist mit den genannten Testgrenzen abgenommen.
