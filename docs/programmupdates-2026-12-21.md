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
IMultiValueConverter. Der vollständige Windows-Sandboxlauf und die praktische
WPF-Abnahme stehen aus.

Für die Abnahme den SandboxTestRunner unter Windows im Debug-Modus ohne
Administratorrechte starten. Im Testcheckup nur tatsächlich geprüfte Versionen
eintragen. Nach dem Speichern die Installationsauswahl erneut öffnen, ohne einen
Installationsauftrag auszulösen. Anschließend die lesende Zwischenprüfung und
den gespeicherten Nachweis nach erneutem Öffnen kontrollieren.
