# JetWars

Ein 3D-Kampfjet-Spiel mit riesiger persistenter Welt, zwei Fraktionen, eroberbaren
Hangars, Missionen, Koop + PvP und frei designbaren Jets. Setting: reale moderne Jets.
Engine: **Unity 6000.7 LTS** (URP, Input System), Sprache: **C#**.

Aktueller Stand: **Phase 0 – Flugprototyp (v0.1)**. Ein Platzhalter-Jet fliegt über
eine Testlandschaft mit Gitter-Boden, Landmarken und Toren. Waffen und Ziele folgen später.

## Starten

1. Unity Hub öffnen → **Add / Add project from disk** → diesen Ordner auswählen.
   (Installierte Editor-Version: `6000.7.1f1`, Linux-Editor mit Windows-Build-Support.)
2. Projekt öffnen, warten bis der erste Import fertig ist.
3. Szene `Assets/Scenes/FlightPrototype.unity` öffnen (wird normalerweise automatisch geladen).
4. **Play** drücken. Die Maus wird gefangen – mit `Esc` gibt man sie im Editor wieder frei,
   ein Linksklick holt sie zurück ins Spiel.

Die Szene wird per Menü **JetWars → Build Flight Prototype Scene** komplett aus Code neu
erzeugt (Materialien, Platzhalter-Jet-Prefab, Welt). Alles Generierte kann jederzeit
gefahrlos gelöscht und neu gebaut werden.

## Steuerung

| Aktion | Maus + Tastatur | Gamepad |
|---|---|---|
| Nicken (Pitch) | Maus hoch/runter oder Pfeil hoch/runter | Linker Stick hoch/runter |
| Rollen (Roll) | Maus links/rechts oder `A` / `D` oder Pfeil links/rechts | Linker Stick links/rechts |
| Gieren (Yaw) | `Q` / `E` | Rechter Stick links/rechts |
| Schub | `W` / `S` | `RT` / `LT` |
| Nachbrenner | `Shift` | `RB` |
| Maus-Virtual-Stick zentrieren | `C` oder Mittelklick | Rechter Stick-Klick |
| Reset (Spawn) | `R` | Start |
| Pitch invertieren | `I` | – |
| Hilfe ein/aus | `F1` | – |

Die Maus wirkt wie ein virtueller Joystick: Sie bleibt in der zuletzt gehaltenen Richtung
(rollen, bis man zurückbewegt oder `C` drückt). Das ist für den Einstieg bewusst so gewählt;
wenn dir das nicht gefällt, ist der erste Umbau auf „Maus nur bei Bewegung" schnell gemacht.

## Was der Prototyp kann

- **Flugmodell** (`Assets/Scripts/Flight/JetFlightModel.cs`): arcade-taugliche Physik mit
  Schub, Luftwiderstand, Energieeffekt (Steigen kostet, Sturz bringt Geschwindigkeit),
  Stall-Sog bei zu wenig Fahrt, Bank-to-Turn-Unterstützung und sanftem Auto-Level.
- **Kameras** (`Assets/Scripts/Cameras/ChaseCamera.cs`): Verfolgerkamera mit Trägheit,
  teilweisem Mitrollen und Sichtfeld-Erweiterung bei hoher Geschwindigkeit.
- **HUD** (`Assets/Scripts/UI/FlightHud.cs`): km/h, Höhe, Schub, Nachbrenner-Anzeige,
  Fadenkreuz mit Banklinie, Warnungen (PULL UP / STALL), Hilfeeinblendung (`F1`).
- **Respawn** (`Assets/Scripts/Flight/JetRespawn.cs`): automatisch bei Bodenberührung
  (y < 2 m), Verlassen des Gebiets, Überschreiten der Maximalhöhe oder per `R`.
- **Szene**: 9 km × 9 km Gitterboden, 110 Landmarken, 5 Tore, Sonne, Nebel, Bloom.
- **Jet**: Platzhalter aus Primitives als Prefab (`Assets/Prefabs/PlayerJet.prefab`),
  inkl. Afterburner-Flammen, die mit Schub und Nachbrenner reagieren.

## Projektstruktur

```
Assets/
  Art/Materials, Art/Textures   generierte Materialien & Gittertextur
  Editor/PrototypeSceneBuilder.cs  baut Prefab, Materialien und Szene
  Prefabs/PlayerJet.prefab      Platzhalter-Jet
  Scenes/FlightPrototype.unity  Spielbare Szene
  Scripts/
    Flight/   JetInputReader, JetFlightModel, JetRespawn, JetVisual
    Cameras/  ChaseCamera
    UI/       FlightHud
  Settings/   URP-Konfiguration (nicht löschen)
```

## Feintuning

Alle Werte sind im Inspector einstellbar (Objekt im Play-Modus anklicken und live ändern):

- **JetFlightModel**: `Top Speed`, `Max Thrust Acceleration` (Beschleunigung 0→Top-Speed),
  `Afterburner Acceleration`, `Gravity Influence`, `Pitch/Yaw/Roll Rate`, `Bank To Turn Rate`,
  `Auto Level Rate`, `Velocity Align Rate`, `Stall Speed`.
- **JetInputReader**: Mausempfindlichkeit (`Mouse Pixels For Full Deflection`), Deadzones,
  `Invert Pitch`, `Start Throttle`.
- **ChaseCamera**: `Offset`, `Look Ahead`, `Roll Follow`, `Base Fov`, `Fov Per Speed`.
- **JetRespawn**: `Spawn Speed`, `Min/Max Altitude`, `World Half Extent`.

## Nächste Schritte (grob)

1. Fluggefühl mit dir abstimmen (Feedback zum Prototyp).
2. Waffen & Ziele: Bordkanone, Zielerfassung, Platzhalter-Drohnen, Trefferfeedback.
3. Baukasten für Jets (Prefab-Teile) + Hangar.
4. Online-Grundlage (FishNet), Gefechtszonen, Strategiekarte.
5. Fraktionen, Eroberung, Missionen, Wingmen, Progression.
