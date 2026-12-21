# Programmupdates – Versionsnachweis und Installationsauswahl

Stand 21.12.2026, Arbeitspaket 1 auf Basis von 0e620ad.

Der Techniker dokumentiert die tatsächlich installierte Version und eine
Prüfquelle, etwa den Info-Dialog des Herstellers. Eine reine Aussage wie
„aktuell“ genügt ohne Versionsnummer nicht. Die Anwendung fragt den Hersteller
nicht selbst ab.

- Eine identische Versionsangabe mit mindestens einer Ziffer ist zulässig.
- Höhere Versionen werden nur bei gleich vielen durch Punkte getrennten,
  vorzeichenlosen numerischen Komponenten akzeptiert. Beispiel: 2.10 > 2.9.
  Abweichende Schemata und Zusätze werden nicht automatisch geordnet.
- Die jüngste zuverlässige Zwischenprüfung ersetzt die Eingangsliste im Dialog.
  Ist die letzte Prüfung unzuverlässig, gibt es bis zur erneuten Prüfung keine
  Kandidaten. Ein Nullbefund belegt nur, dass WinGet keinen Bedarf meldet.
- Manuell bestätigte Ziele werden für dasselbe Paket und dieselbe Quelle
  aus der Installation genommen. Meldet WinGet später ein bereits abgedecktes
  oder nicht vergleichbares Ziel, bleibt die Abweichung zur Prüfung sichtbar.
  Ein nachweislich höheres Ziel ist neuer Updatebedarf.
- Exitcode 0 allein ist kein Installationsnachweis. Eingangsdaten, frühere
  Fehlversuche, technischer Abschlussbefund und Bewertungsmodell bleiben getrennt.

## Prüfung

Debug- und Release-Build mit .NET SDK 10.0.101 und Windows-Targeting unter Linux.
54 Tests direkt aus der Debug-Assembly bestanden (13 Versionsnachweise,
15 Paketstatus, 10 WinGet-Ausgaben, 16 Zwischenprüfungen). Die neun Tests der
Fortschrittsanzeige bestanden separat mit einer Ersatzschnittstelle für
IMultiValueConverter.

## Windows-Abnahme am 21.12.2026

Geprüfter Anwendungsstand `79f4740`. Der SandboxTestRunner bestand unter
Windows ohne Administratorrechte alle 201 Tests in 21 Blöcken. Die vier
bekannten CS8602-Warnstellen in Bereinigungstests bleiben bestehen.

Der Praxistest im Release-Build bestätigte folgenden Ablauf:

- 12:28 Uhr – drei Updates im Eingangsscan. WinGet bot für Logitech G HUB
  die Version 2026.8.1032159 an.
- 12:47 Uhr – die in G HUB unter Einstellungen → Info angezeigte neuere
  Version 2026.8.1050084 wurde mit Prüfquelle als manueller Nachweis gespeichert.
  Die Installationsauswahl enthielt nur Session und Windows-Terminal.
- 13:04 Uhr – die zuverlässige Zwischenprüfung meldete diese beiden Updates.
  G HUB erschien unter „Im Zwischenbefund nicht mehr offen“.
- Nach vollständigem Schließen und erneutem Start der Anwendung waren der
  Eingangsbefund, der Nachweis einschließlich Prüfquelle und die Zwischenprüfung
  weiterhin sichtbar. Die Aufgabe blieb wegen der zwei übrigen Updates offen.

Arbeitspaket 1 ist mit dieser Testabdeckung abgenommen. Ein nach der
Zwischenprüfung fortbestehender Quellenkonflikt wurde automatisiert geprüft.
Im Praxistest meldete WinGet G HUB zu diesem Zeitpunkt nicht mehr.
Die Abschlusskontrolle des laufenden Checkups steht noch aus.

Für Arbeitspaket 4 bleibt der geringe Kontrast der Programmauswahl im
dunklen Design vorgemerkt. Debug und Release verwenden jeweils eine eigene
Datenbank im Data-Unterordner des Programmverzeichnisses.
