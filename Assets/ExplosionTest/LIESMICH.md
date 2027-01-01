# Neue Explosionen für JetCombat

Feuer, Rauch, Erde, Glut und Asche aus räumlichen Simulationen: in einer Testszene und im richtigen Spiel.

## Ins Spiel einbauen
1. Unity öffnen und Play beenden.
2. **Assets → Import Package → Custom Package…**, `JetWars-Explosion.unitypackage` wählen, alles angehakt lassen, **Import**.
3. Menü **JetWars → Install New Explosions**. Danach auf **OK** klicken, warten, bis Unity geladen hat, und Play drücken.

Zurück zu den alten Explosionen: **JetWars → Remove New Explosions**. Danach darf auch der Ordner `Assets/ExplosionTest` weg.

## Was sich im Spiel ändert
| Treffer | Neu |
|---|---|
| Luft, Drohne, eigener Jet | Feuerball, der rundum offen ist und mit dem Ziel weiterfliegt |
| Boden | Feuerball, Erde, Staub, Flammen, Rauchsäule |
| Hauswand | Feuer bricht nach außen, hellerer Rauch, Flammen, Rauchsäule |
| Wasser | weiße Fontäne, heller Dampf |

Blitz, Licht, Druckwelle, Trümmer, Krater, Ton und Wackeln macht weiter das Spiel. Kleine Feuer abgestürzter Teile und die Rauchspuren sind noch die alten.

Eigene Waffen wie die Atombombe und Feuerbälle über 320 m behalten ihr Aussehen.

Geändert werden drei neue Zeilen und eine angepasste Zeile in `ExplosionDirector.cs`, dazu je eine Schutzzeile in `FxLayers.cs` und `SmokeTowers.cs`. Eigene Änderungen in diesen Dateien bleiben erhalten. Sieht eine Datei anders aus als erwartet, lässt das Menü sie in Ruhe und sagt es.

## Wenn es ruckelt
Die Bremse arbeitet von selbst: Dauert ein Bild länger als 11 ms und mehr als 1,5-mal so lang wie ohne Explosion, wird der Rauch gröber gerechnet. Einstellen: `Assets/ExplosionTest/Resources/GameExplosion`, Bauteil **Game Explosions**.

## Meldungen in der Console
- `[JetWars] Explosion: … FPS im Schnitt`: was die ersten vier Sekunden einer Explosion kosten.
- `[JetWars] SCHULDIG an den roten IsFinite-Meldungen`: nennt das Objekt, das an einem ungültigen Ort liegt. Partikel werden dabei gleich entfernt.
- `[JetWars] … mit ungültigen Zahlen verhindert`: Der Schutz hat gegriffen. Hinter „Aufruf“ steht, welcher Code es war.

## Testszene
Menü **JetWars → Explosion Test Scene**, Play startet von selbst.

| Taste | Wirkung |
|---|---|
| Leertaste | neue Explosion |
| 1 / 2 / 3 / 4 | Feld / Haus / Wald / Luft |
| F | Vorbeiflug wie im Jet |
| T | Zeitlupe |
| A | automatische Wiederholung an und aus |
| Maus ziehen, Mausrad | drehen, Abstand |

## Nicht geprüft
Der Einbau ins Spiel lief noch nie in Unity. Geprüft ist außerhalb: Shader übersetzt und gezeichnet, C#-Code gegen ältere Unity-Bibliotheken übersetzt, die Änderung an `ExplosionDirector.cs` (Stand v0.24) hin und zurück.

## Lizenzen
- Simulationen, Shader und Code: selbst gemacht, ohne fremdes Material.
- Bäume (Fir Tree 01, Jacaranda Tree) und Ackerboden (Farm Soil): Poly Haven, CC0, frei weiterzugeben.
