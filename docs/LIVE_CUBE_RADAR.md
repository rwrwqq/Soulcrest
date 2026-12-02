# Live Cube Radar

Soulcrest zeigt Hidden Cubes jetzt nicht nur als mögliche Spawnpunkte (Karte, Cube Groups), sondern
auch **live**: Cubes, die der Server gerade in deiner Nähe meldet, erscheinen auf demselben
Minimap-/Weltkarten-Overlay wie die Cube-Spots, mit Entfernung und Höhe, und ein Alarmton meldet
jeden neuen Cube. Erkennung und Alarm stammen aus [Cube Radar](https://github.com/dr89mh/aion2-cube-radar)
(GPL-3.0), siehe `THIRD_PARTY_NOTICES.md`. Stand: Soulcrest 0.18.5 mit der Cube-Logik von Cube Radar 0.11.0.

**Stand:** Soulcrest **0.18.4** (NewAge-BD/Soulcrest, Tag `v0.18.4`) + Cube-Erkennung aus Cube Radar
**0.10.1** (dr89mh/aion2-cube-radar, `c746540`). Die Cube-Logik (Records, Status, Templates, Sende-Radius)
ist seit Cube Radar 0.8.2 unverändert; spätere Cube-Radar-Versionen haben nur den Pfeil-Modus und ein
Gegner-Radar ergänzt, die hier nicht enthalten sind.

## Wie es funktioniert

- Soulcrest liest den Server→Client-Verkehr bereits passiv mit Npcap (Soul-Tracker, Loot-Tracker).
  Das Radar hängt sich als reiner Beobachter an dieselben, schon entschlüsselten Nachrichten
  (`NetworkLootService.HiddenCubes.cs`). Es gibt **keine zweite Aufzeichnung**, keine Speicherzugriffe,
  keine Injektion, nichts wird gesendet. Die bestehende Soul-/Loot-Auswertung bleibt unverändert.
- Ausgewertet werden nur sechs Record-Typen: Objekt erscheint (`34 36`), verschwindet (`35 36`),
  wird geöffnet (`38 36`, `3a 36`), Kartenwechsel (`21 36`) und Teleport (`23 36`).
- Cube-Kennungen: 1200039 und 1200041 (Verteron, bestätigt), 1301199 (Altgard, Hypothese). Weitere
  lernt das Radar selbst: wird ein Objekt mit dem Hidden-Cube-Schlüssel geöffnet, wird seine Kennung
  dauerhaft gespeichert (`%LOCALAPPDATA%\Soulcrest\learned\hidden-cube-templates.json`); erscheint ein
  Objekt genau auf einem bekannten Cube-Spot der Karte, gilt seine Kennung für die laufende Sitzung.
- Spielkoordinaten (Zentimeter) werden exakt in Kartenkoordinaten umgerechnet: Die Umrechnung wird
  aus den Ressourcenpunkten des Kartenpakets (`resource-nodes.json`, die native und Kartenkoordinaten
  enthalten) bestimmt. Karten ohne passende Daten zeigen keine Live-Cubes (Hinweis in den Einstellungen).
- Die eigene Position kommt aus dem Minimap-Tracking von Soulcrest und aus Kartenwechsel-/Teleport-Records.

## Anzeige

| Farbe | Bedeutung |
|---|---|
| Rot, leuchtend | Cube sichtbar (in Senderreichweite) |
| Orange, gestrichelt | außer Sicht, steht vermutlich noch da |
| Gelb | wird gerade geöffnet |
| Grau mit Kreuz | geöffnet oder weg (verschwindet nach einer Minute) |

Liegt ein Cube außerhalb des sichtbaren Kartenausschnitts, zeigt ein Pfeil am Rand die Richtung.
Unter dem Symbol stehen Entfernung und Höhenunterschied (▲ über dir, ▼ unter dir).

## Cubes ausblenden und verfallen lassen (aus Cube Radar 0.11.0)

- **Ausblenden:** Cubes, die du nicht einsammeln kannst oder willst, blendest du aus – per Knopf in den
  Einstellungen oder per Hotkey *Nächsten Live-Cube ausblenden* (Overlay → Karten-Overlay → Overlay-Hotkeys,
  frei belegbar, z. B. Strg+Umschalt+Entf wie im Cube Radar). Ausgeblendet wird der nächste sichtbare Cube
  (sonst der nächste außer Sicht). Er bleibt ausgeblendet, solange er existiert, auch wenn er die Sichtweite
  verlässt und neu gesendet wird, und löst keinen Alarm mehr aus. *Ausgeblendete wieder zeigen* holt alle zurück.
- **Verfallen:** Ein Cube ohne Neuigkeit (Sichtung, erneutes Senden, Statuswechsel) verschwindet nach
  10 Minuten (einstellbar: nie/5/10/20/30). Kommt er später wieder in Sicht, erscheint er neu mit Alarm.
  Begründung im Cube Radar (FINDINGS B13): Bei 164 geöffneten Cubes lagen höchstens 4,7 Minuten zwischen
  erster Sichtung und Öffnen.

## Einstellungen

Overlay → Karten-Overlay → **Live Cube Radar**: Radar an/aus, Alarmton an/aus, Lautstärke, Ton testen,
Verfallszeit, nächsten Cube ausblenden, ausgeblendete wieder zeigen. Der Hotkey steht darunter bei den
Overlay-Hotkeys des Karten-Overlays.

## Bauen

- Lokal (Windows, .NET 10 SDK, Inno Setup 7): wie in der README beschrieben, `dotnet build`,
  `dotnet test`, `scripts/Build-Installer.ps1`.
- Über GitHub: Repository forken, diesen Stand hochladen, unter *Actions* den Workflow
  **Build (Live Cube Radar)** starten. Der Installer liegt danach als Artefakt am Lauf.

## Nicht übernommen

- **Gegner-Radar** (Cube Radar ab 0.9.0: Positionen, Namen, Klassen und PvP-Ränge fremder Spieler). Das zeigt
  anderen Spielern gegenüber verdeckte Positionen an und widerspricht außerdem Soulcrests eigener Grenze
  „keine Netzwerk-Spielerkoordinaten und keine fremden Spieler auswerten“ (`SAFETY.md`).
- **Pfeil über dem Charakter** (Cube Radar 0.10.x): braucht die Kamerarichtung aus dem Minimap-Sichtkegel, die
  Soulcrest bisher nicht erkennt. Die Randpfeile und Linien auf der Minimap zeigen die Richtung weiterhin.
- **Aufnahmen aufräumen** (Cube Radar 0.11.0, `CaptureRetention`): betrifft Cube Radars eigene
  `captures\radar_*`-Ordner, die es in Soulcrest nicht gibt.

## Hinweise

- Nutzung auf eigenes Risiko: Laut Cube-Radar-README stuft der NCSOFT-Support Software, die
  Spieldaten mitliest, als Verstoß gegen die Nutzungsbedingungen ein. Das gilt für Soulcrests
  bestehenden Soul-Tracker genauso.
- Die automatische Update-Funktion von Soulcrest kann eine neuere offizielle Version ohne das Radar
  installieren. Wer das Radar behalten will, nimmt Updates nur aus dem eigenen Build.
