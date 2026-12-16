# Weber IT Checkup Assistant – Übergabe vom 16.12.2026

Stand des Anwendungscodes vor dieser Übergabe ist `8a2bd77` auf `main`.

## Abgenommener Kern

Beim letzten dokumentierten Testlauf bestanden 193 von 193 Tests. Für diese Übergabe wurde kein neuer Testlauf ausgeführt. Der Release-Praxistest, die Bereinigung, das Bewertungsmodell V4, die Verknüpfung von Bewertung und Aufgaben sowie der PDF-Kundenbericht waren abgenommen.

Nach einer vollständig durchgelaufenen Bereinigung wartet die Aufgabe auf Kontrolle. Die Zwischenprüfung bleibt erreichbar. Von Windows gesperrte Einzeldateien dürfen einen ansonsten vollständigen Durchlauf nicht als Abbruch erscheinen lassen. Ein abgebrochener oder unvollständiger Lauf darf nicht als vollständig gelten.

## Offene Praxistests

Zuerst den aktuellen Stand mit dem vorhandenen SandboxTestRunner prüfen. Die folgenden Prüfpunkte sind Vorschläge für die praktische Abnahme. Ergebnisse erst nach tatsächlichem Test eintragen.

- [ ] Kontrollierter Neustart auf einem Testsystem. Vorher den Sitzungs- und Aufgabenstand festhalten. Nach dem Neustart prüfen, ob der richtige Checkup mit nachvollziehbarem Status fortgesetzt werden kann.
- [ ] Manuelle Versionsbestätigung. Vorher und nachher die angezeigte Version und den Aufgabenstatus vergleichen. Nach erneutem Öffnen prüfen, welche Angaben erhalten bleiben.
- [ ] Umfangreicher Autostartbestand. Erfasste Einträge mit dem Testbestand vergleichen und Bedienbarkeit sowie Aufgabenanzeige prüfen. Für den Sichttest keine Autostarteinträge ändern.

Bei Abweichungen die Reproduktionsschritte und das tatsächlich beobachtete Ergebnis festhalten. Bestätigte Fehler gezielt beheben und mit einem Regressionstest absichern, soweit automatisierbar.

## Danach

Als nächste Entwicklungsphase ist Sprint 57 mit dem Reparaturcenter vorgesehen. Vor Beginn die vorhandenen Funktionen und den vereinbarten Umfang abgleichen. Der abgenommene Kern bleibt bei erfolgreicher Prüfung unverändert. Keine automatischen Löschungen, Reparaturen oder Neustarts im Rahmen der Bestandsaufnahme.
