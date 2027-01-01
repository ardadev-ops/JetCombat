# Roadmap

Jeder Meilenstein endet mit Spieltest, FPS-Messung und Commit.

## M0: Absichern (läuft)
- [x] Alle Änderungen seit v0.10 committen, `.gitattributes`
- [x] Assembly Definitions
- [x] Erste Tests für Flug, Raketenlenkung und Schaden
- [x] Dokumentation
- [x] Messung, die die Ursache von Rucklern ins Log schreibt
- [x] Tests in Unity ausgeführt: 20 bestanden
- [x] v0.18 im Spiel geprüft: Raketen fühlen sich gut an, Waffen sollen realistischer werden
- [ ] Realistischere Kanone und Raketen im Spiel prüfen (v0.19)
- [x] Ruckler eingegrenzt: nur in der ersten halben Sekunde nach dem Start

## Grafik (läuft, `docs/GRAFIK.md`)
- [x] Himmel, Wolken, Wasser, Jet, Effekte, Gelände, Ton
- [x] AgX, Dunst in zwei Schichten, Wolkenstufen, Jet-Lack, Ufer, Bewegungsunschärfe
- [ ] In Unity ansehen und mit **JetWars → Measure Graphics** messen
- [ ] Entscheidung über ein fertiges Jet-Modell (`docs/RESEARCH.md`, Abschnitt 7)

### In Richtung Ace Combat 8: sechs Stufen, je Durchgang eine
- [ ] **Stufe 1, Fehler beheben (v0.27):** programmiert, offline geprüft. Fertig, sobald im Unity-Log `Invalid pixels ...: 0` steht und fünf Minuten Nachbrenner ohne weißen Fleck bleiben.
- [ ] Stufe 2, Licht, Dunst und Farbe
- [ ] Stufe 3, Jet
- [ ] Stufe 4, Wolken
- [ ] Stufe 5, Wasser
- [ ] Stufe 6, Boden und Stadt

## Bibliotheken (`docs/BIBLIOTHEKEN.md`)
- [x] Alle zehn Projekte übertragen, gegen die Originale geprüft und eingebaut
- [ ] In Unity: **Run Tests**, Krater, Trümmer, Wasser, Boden und Flucht der Drohnen ansehen, FPS messen

## Flugphysik (läuft)
- [x] Kurvenrate nach Tempo, Regler `turnRealism`, G-Last aus der Flugbahn, Energie, Masse, Strömungsabriss
- [x] Bewegte Ruder, Dampf auf den Flügeln, Dampfkegel
- [x] Szene in Unity gebaut, Dampf und Kegel auf Standbildern geprüft, 52 Tests bestanden
- [ ] Im Spiel fliegen, Gefühl und FPS prüfen

## Explosionen (läuft)
- [x] Acht Arten, Schichten, Nachexplosionen, Brände, Rauchsäule, Raketenschweif, Ton, Kamerastoß, Gamepad
- [x] v0.25: räumliches Feuer, Größe, Druckwelle, Blendung, Zerbrechen, Krater, Testserien
- [ ] Szene in Unity bauen, Bilder `series_*.png` und `20_` bis `26_` ansehen, **Run Tests**
- [ ] **JetWars → Measure Explosions**: 1 % low über 60 FPS bei 4 Abschüssen in 3 s, Objektzahl bleibt gleich
- [ ] Im Kampf prüfen: Sind Fadenkreuz und Gegner durch den Rauch noch erkennbar?

## Zerstörung: drei Stufen, je Durchgang eine
- [ ] **Stufe 1, Feuer mit Tiefe und reagierende Umgebung (v0.28):** programmiert, offline geprüft. Fertig, sobald die Bilder `27_wood_*`, `25_building_*` und `series_*` aus Unity stimmen und **Measure Explosions** keinen Ruckler über 33 ms zeigt.
- [ ] Stufe 2, Häuser brechen und stürzen ein
- [ ] Stufe 3, Kettenreaktion auf dem Fliegerhorst

## Sound (läuft)
- [x] CC0-Aufnahmen in Schichten, Varianten, Mischung nah/mittel/fern, Echo, Druckwelle, Begrenzer
- [x] Spielszenen offline durchgerechnet: Summe höchstens -1 dBFS, zehn Explosionen in 5 s verdrängen nur fast verklungene Töne
- [x] An die großen Explosionen angepasst: Reichweite nach Feuergröße, Höhepunkt beim Auseinanderbrechen, Aufschlag der Teile, 28 Stimmen für Explosionen und 10 für Echos
- [ ] Szene in Unity bauen, **Run Tests** (zusammen 88 Tests), Hörliste durchgehen
- [ ] Im Spiel anhören (Kopfhörer und Laptop), FPS vergleichen: vorher 106 bis 128 im Schnitt, 1 % low 72 bis 84, `render scale` 1,00

## M1: Eine spielbare Mission
Gemeinsame Schnittstelle für Ziele, `MissionDirector`, Bodenziele, Aufprall an Gebäuden.
**Fertig, wenn** jemand Fremdes die Mission ohne Hilfe zu Ende spielt.

## M2: Kampf mit Tiefe
Gegnerische Raketen, Warnungen, Täuschkörper, drei Gegnerrollen, Wolken stören die Aufschaltung.
**Fertig, wenn** drei Testspieler Bremse, Nachbrenner und Ausweichen von sich aus nutzen.

## M3: Anzeige und Aufbau
HUD auf uGUI, Ereignisse für Ton und Effekte, Szenen-Builder aufteilen.

## M4: Jets und Fortschritt
Jet-Werte als Daten, drei Jets, echtes Modell, zweite Waffe, Menü, Speichern.

## M5: Kleine Kampagne
Drei bis fünf Missionen, Funksprüche, Wertung, fertiger Build.

## Danach
Hangar und Jet-Baukasten, Online-Modus, Fraktionen und Eroberung.

## Bekannte Fehler
- Zwei lange Bilder (200 und 95 ms) in der ersten halben Sekunde nach dem Start von Play. Die genaue Ursache ist offen. In den gemessenen 20 Sekunden Flug danach gab es keinen Ruckler.
- Rund 43 KB Speichermüll pro Bild im Editor. Verursacher noch nicht gemessen, `OnGUI` im HUD ist verdächtig (M3).
- Der Jet fliegt durch Gebäude (M1).
- Kein Online-Backup des Repos.

## Messwerte
| Stand | Ø FPS | 1 % low | Ort |
|---|---|---|---|
| v0.18, Editor | 128–139 | 76–88 | verschiedene |
| STP und Regler, Test-Player 1440p | 203–205 | 85–93 | 3 × 6 s echter Flug, vorher 136 |
| M0, Editor | 122 | 76 | 20 s Flug, schlechtestes Bild 18 ms |
| Grafik-Umbau vor Etappe 4, Editor | 119–142 | 75–85 | 6 × 20 s Flug, `render scale` 1,00, schlechtestes Bild 34 ms |
| Vor der Flugphysik, Editor | 110–121 | 67–74 | 2 × 20 s Flug, `render scale` 1,00, schlechtestes Bild 23 ms |
| Vor den Explosionen, Editor | 115–134 | 71–76 | 3 × 20 s Flug, `render scale` 1,00, schlechtestes Bild 30 ms |
| Vor den großen Explosionen (v0.24), Editor | 106–121 | 68–79 | 20-s-Flüge, `render scale` 1,00, schlechtestes Bild 31 ms |
| Vor Grafik-Stufe 1 (v0.25), Editor | 105–125 | 63–76 | 20-s-Flüge, `render scale` 1,00, zwei Ruckler von 102 und 57 ms |
| Vor Zerstörung Stufe 1 (v0.27), Editor | 99–115 | 61–77 | 20-s-Flüge, `render scale` 1,00, schlechtestes Bild 39 ms |

Ziel: 200 FPS bei 1440p, also höchstens 5 ms pro Bild.

## Testliste vor jedem Commit
- [ ] **JetWars → Run Tests** ohne Fehler
- [ ] Szene baut ohne Fehler
- [ ] Start, Kurven, Rolle, Bremse, Nachbrenner
- [ ] Kanone und Rakete treffen, Abschuss zählt, Zielen bleibt bei Explosionen stabil
- [ ] Eigener Abschuss, Neustart, `R`
- [ ] FPS im Log über 60
