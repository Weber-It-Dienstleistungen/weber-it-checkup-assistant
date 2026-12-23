# HardwareProbe

Eigenständige .NET-10-Konsole zur Diagnose unter Windows. Keine Projektverweise auf die App, keine Treiberinstallation, kein Zugriff auf die Checkup-Datenbank. Der Probeprozess sendet ausschließlich lesende Anfragen und schreibt auf die Konsole. Der SDK-Build erzeugt die üblichen bin- und obj-Verzeichnisse.

In einer administrativen PowerShell im Repository starten.

~~~powershell
dotnet run --project ".\tools\HardwareProbe\HardwareProbe.csproj" -c Release
~~~

Die Suche verwendet die aktiven Geräte- und Akkuschnittstellen von SetupAPI. Die Nummer hinter # ist der Index der Schnittstelle. Für die Zuordnung zum Datenträger zählt die über den Handle ermittelte PhysicalDrive-Nummer. Auch virtuelle Laufwerke können eine Schnittstelle bereitstellen. Die ersten fünf PnP-Ebenen zeigen Gerätebeschreibungen und Treiberdienste.

Beide NVMe-Abfragen laufen unabhängig vom Bustyp und voneinander. 50 fragt das Gerät ab, 49 den Adapter. Ein Adapter kann mehrere Laufwerke bedienen. Adapterwerte daher ohne weiteren Nachweis keinem einzelnen Laufwerk zuschreiben. Fehler bei nicht unterstützten Protokollen sind zu erwarten. Fehlernummer, Rückgabelänge und Deskriptor unterscheiden fehlgeschlagene Aufrufe von nicht auswertbaren Antworten. Kein proprietärer Passthrough und keine automatische Bewertung.

Der Akku wird direkt über den Windows-Batterietreiber abgefragt. Stimmen seine Angaben mit WMI überein, können beide dieselbe Firmwarequelle haben. Relative Einheiten sind keine mWh. Null Ladezyklen sind mehrdeutig. USB-USVs können als Kurzzeitbatterien erscheinen.

Die Ausgabe kann Modellangaben und rohe SMART-Daten enthalten. Vor Weitergabe prüfen. Bei Bedarf für die Auswertung die lange SMART-Hexzeile auslassen.

Der Rückgabecode 0 bedeutet abgeschlossene Erkennung, auch wenn einzelne Messungen scheitern. 1 meldet Fehler bei Erkennung oder Geräteöffnung, 2 einen Aufruf außerhalb von Windows oder ungültige Argumente.

## Offline-Test ohne Gerätezugriff

~~~powershell
dotnet run --project ".\tools\HardwareProbe\HardwareProbe.csproj" -c Release -- --self-test
~~~
