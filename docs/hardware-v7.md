# Hardwarebewertung V7

## Aktueller Zustand

V7 gilt für neue Checkups. Eine laufende V6-Abschlusskontrolle behält die V6-Gewichtung. Normaler Verschleiß und verringerte Akkukapazität allein verändern den V7-Score nicht. SMART-Ausfallprognosen, kritische NVMe-Warnbits, nicht korrigierbare Fehler und relevante Hardwareereignisse bleiben eigenständige Befunde. Die Punktzahl ist keine Angabe zur Restlebensdauer. Fehlende Messwerte schränken die Datenqualität ein.

## Messung

Die App und HardwareProbe verwenden denselben SetupAPI-Zugriff. Die App ordnet die Datenträgerschnittstelle über die Gerätenummer zu. Sie fragt das NVMe Health Log 02h am Gerät unabhängig vom gemeldeten Bustyp ab. Adapterweite Daten dienen nur der separaten Diagnose. Gültige native Werte gehen vor Windows-Zuverlässigkeitszählern. Die App verwendet keine externen SMART-Programme.

Für Systemakkus fragt die App den Batterietreiber ab. Bei fehlenden Informationen bleibt WMI als Rückfalloption erhalten. Gleiche Werte für Auslegung und Vollladung ohne belastbare Referenz erlauben keine Aussage zum Verschleiß. Die Akkuseriennummer wird für den Vergleich als Hash gespeichert. Ein nicht unterstützter Zykluszähler bleibt unbekannt.

## Planung für die kommenden 365 Tage

Die Prognose verwendet den aktuellen Scan und den jüngsten passenden Kontrollscan eines abgeschlossenen Besuchs desselben Kundengeräts im Abstand von 90 bis 730 Tagen. Das Intervall ist eine interne Planungsregel. Ein kurzer Abstand kann Rundungsfehler verstärken. Komponentenwechsel, fehlende eindeutige Kennungen, Datenlücken und rückläufige Verschleißwerte unterbrechen den Vergleich. Für SSDs werden nur gerätebezogene native Messungen der neuen Erfassung zugelassen. Bei Akkus müssen Referenzkapazität und Einheit übereinstimmen.

Die lineare Hochrechnung addiert zum aktuellen Verschleiß die gemessene Veränderung multipliziert mit 365 und geteilt durch die verstrichenen Kalendertage. Die Planung warnt bei Erreichen von 100 Prozent NVMe-Nennverschleiß oder Unterschreiten beziehungsweise Erreichen von 60 Prozent Akkukapazität. Die Akkuschwelle ist eine interne Servicegrenze. Beide Werte sind unabhängig von der tatsächlichen Ausfallwahrscheinlichkeit. Eine akute SMART-Ausfallprognose verlangt auch ohne Verlauf sofortige Maßnahmen. Für HDDs wird kein Ausfalltermin errechnet.

## Windows-Abnahme

Aus dem Repository in einer administrativen PowerShell jeweils einen Befehl ausführen.

~~~powershell
dotnet run --project ".\src\WeberIT.Checkup.App\WeberIT.Checkup.SandboxTestRunner\WeberIT.Checkup.SandboxTestRunner.csproj" -c Debug
dotnet run --project ".\src\WeberIT.Checkup.App\WeberIT.Checkup.App\WeberIT.Checkup.App.csproj" -c Release
~~~

1. Neuen Checkup starten und V7 prüfen. Auf einem RAID-gemeldeten NVMe-Laufwerk Quelle, Verschleiß, Betriebsstunden und Schreibzähler mit HardwareProbe vergleichen.
2. Angaben des Akkutreibers prüfen. Bei unklarer Referenz darf keine Prozentprognose entstehen.
3. Ohne passende Historie müssen die Grenzen der Prognose erkennbar sein. Bei einem zweiten Scan am selben Tag darf kein künstlicher Jahreswert entstehen.
4. Kontrollscan, Dialog, PDF und gespeicherten Besuch prüfen. Der Kundenbericht zeigt die Planung vor der Zusammenfassung. Die automatisierten Tests verwenden synthetische Warnfälle. Keine Hardwarefehler am Kundengerät provozieren.
