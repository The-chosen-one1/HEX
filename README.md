<img src="logos/maske.png" width="140" alt="HEX Logo">

# HEX

Eine kleine Windows-App für die ASUS ROG Strix Scope II 96 (deutsches Layout, per Kabel). Sie steuert das Licht der Tastatur ohne Armoury Crate.

![Licht](bilder/licht.png)

## Was sie kann

- Lichteffekte, Farbwechsel und einzelne Tasten bemalen
- Musiklicht, das auf Bass, Stimme, Snare und Drops reagiert. Leise Musik wird automatisch ausgeglichen, die Stärke ist von -5 bis +5 einstellbar
- Farben aus dem Cover vom laufenden Song
- Farben aus SignalRGB übernehmen und eigene Anzeigen darüberlegen
- Zwei Lichter für den ganzen PC in SignalRGB: „HEX Lila“ (ruhig, tief) und „HEX Musik“ (im selben Takt wie die Tastatur)
- Anzeigen für Caps, Num, Windows-Sperre, stummes Mikro und Lautstärke
- Eigene Lichter und Profile zum Durchschalten, Fn + Pfeile und Rad für Helligkeit
- Eigene Tastenkombis mit bis zu 6 Tasten, zum Beispiel Alt + M + Q, auch ganz ohne Ctrl oder Alt: Aktionen, andere Tasten, Text oder Programme öffnen
- Spielblocker: für jede Kombi und jedes Makro einzeln festlegen, ob es in Spielen geht
- Kategorien, die man nicht braucht, lassen sich ausschalten
- Eigene Funktion für das Rad, zum Beispiel Zoom oder Tabs wechseln
- Speed Tap per Klick, Fn + Caps oder automatisch pro Spiel
- Spotify-Modus fürs Rad: Lautstärke in der Spotify-App, einmal, zweimal, dreimal drücken und halten frei belegbar
- Makros in drei Schritten: aufnehmen, Taste wählen, Ablauf einstellen. Jeder Schritt lässt sich ändern. Dazu Vorlagen, Wiederholung und Tempo
- Ein Licht fest in der Tastatur speichern
- Sagt Bescheid, wenn es neue Firmware gibt (fragt einmal pro Woche bei ASUS nach, abschaltbar)
- Acht Logos zur Auswahl
- Läuft still neben der Uhr und braucht dort rund 8 MB Arbeitsspeicher

## Installieren

1. Unter [Releases](../../releases) die Datei `HEX.zip` laden und entpacken, zum Beispiel nach `Dokumente\HEX`.
2. `HEX.exe` starten. Falls Windows warnt: Das kommt daher, dass die App nicht signiert ist.
3. In den Einstellungen „Mit Windows starten“ einschalten.

Die eigenen Einstellungen landen im Ordner `daten` neben der App. Sie sind nicht Teil dieses Projekts.

## Selbst bauen

Es wird nichts extra gebraucht, der Compiler steckt in Windows:

```powershell
powershell -ExecutionPolicy Bypass -File quellcode\bauen.ps1
```

Selbsttest: `HEX.exe --selbsttest <ordner>`

Die Logos sind mit Blender gerechnet, die Baupläne liegen in `logos/bauplan`.

---

Privates Projekt, kein offizielles Produkt von ASUS. ROG und Strix sind Marken von ASUS.
