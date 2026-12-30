# JetWars

Ein 3D-Kampfjet-Spiel mit riesiger persistenter Welt, zwei Fraktionen, eroberbaren
Hangars, Missionen, Koop + PvP und frei designbaren Jets. Setting: reale moderne Jets.
Engine: **Unity 6000.7 LTS** (URP, Input System), Sprache: **C#**.

Aktueller Stand: **Phase 0 – Flugprototyp (v0.2)**. Ein Platzhalter-Jet fliegt über
eine Testlandschaft mit Gitter-Boden, Landmarken und Toren. Bordkanone und Ziel-Zoom
sind als Platzhalter dabei; echte Ziele und Schaden folgen in Phase 1.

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

Fliegen geht nur mit **WASD**, die Maus ist für Schießen und Zielen reserviert.

| Aktion | Maus + Tastatur | Gamepad |
|---|---|---|
| Nase runter / Sturz | `W` | Linker Stick hoch |
| Nase hoch / Steigen | `S` | Linker Stick runter |
| Links kurven | `A` | Linker Stick links |
| Rechts kurven | `D` | Linker Stick rechts |
| Feuer (Bordkanone) | Linke Maustaste | `RT` |
| Zielen (Zoom + enges Fadenkreuz) | Rechte Maustaste | `LT` |
| Nachbrenner | `Shift` | `RB` |
| Reset (Spawn) | `R` | Start |
| Pitch umkehren (`W` = Nase hoch) | `I` | – |
| Hilfe ein/aus | `F1` | – |

- **Schub ist automatisch**: Der Schub läuft von allein auf 100 %, `Shift` schaltet den
  Nachbrenner dazu.
- **A/D kurvt, nicht nur rollt**: Der Jet legt sich in die Kurve (bis 60° Schräglage) und
  dreht sich von selbst in die Richtung; lässt du `A`/`D` los, richtet er sich wieder gerade.
  Mit `S` ziehst du die Kurve enger.
- **W = Nase runter** ist die klassische Joystick-/GTA-Belegung. Falls du lieber `W` für
  Nase hoch willst: `I` drücken (HUD zeigt dann `PITCH INVERTED`) oder `Invert Pitch` im
  Inspector anhaken. In `JetFlightModel`/`JetInputReader` ist die Zuordnung jederzeit änderbar.
- Der Gamepad-Rechte-Stick giert zusätzlich direkt (Feintuning, optional).

## Was der Prototyp kann

- **Flugmodell** (`Assets/Scripts/Flight/JetFlightModel.cs`): arcade-taugliches Flugmodell mit
  Schub, Luftwiderstand, Energieeffekt (Steigen kostet, Sturz bringt Geschwindigkeit),
  Stall-Sog bei zu wenig Fahrt, Bank-to-Turn und automatischem Geradeausrichten.
  Die Fluglage (Kurs, Nickwinkel, Schräglage) wird direkt aus dem Zustand berechnet statt
  über Physik-Drehmomente, dadurch bleiben Rollen, Kurven und Loops sauber getrennt und der
  Jet kann nicht ins Trudeln geraten.
- **Eingabe** (`Assets/Scripts/Flight/JetInputReader.cs`): WASD, Maus für Feuer/Zielen,
  optionaler Nachbrenner; alles auch per Gamepad.
- **Bordkanone** (`Assets/Scripts/Combat/JetGun.cs`): Platzhalter-Zwillingskanone mit
  15 Schuss/s im Wechsel aus zwei Mündungen, gepoolten Leuchtspur-Tracern mit HDR-Glühen
  und echten Einschlägen (jede Kugel wird pro Frame gegen die Welt gestrahlt).
  **Zielhilfe:** Die Kugeln fliegen nicht mehr stur geradeaus, sondern konvergieren auf den
  Punkt unter dem Fadenkreuz (700 m, bzw. die Weltoberfläche darunter). Kommt eine Drohne
  ins Visier (bis 4° Abstand zum Fadenkreuz), wird sie automatisch verfolgt – inklusive
  kleinem Vorhalt wegen der Schwebe-Bewegung – und das HUD markiert sie mit orangen
  Klammern und `LOCK`.
  Dauerfeuer erhitzt den Lauf: bei 100 % `OVERHEAT` (Zwangspause, bis die Hitze unter
  25 % gefallen ist). Noch ohne Sound und Mündungseffekte.
- **Übungsziele** (`Assets/Scripts/Combat/PracticeTarget.cs`): 12 schwebende Drohnen
  entlang der Strecke ab dem Start, mit Leuchtkern und roten Flügeln. Treffer lassen sie
  weiß aufblitzen und kosten Leben (100 LP, 12 Schaden pro Kugel ≈ 9 Treffer); bei 0
  explodieren sie (Feuerball, Funken, Rauch) und erscheinen nach 4 s neu.
- **Effekte & Trefferfeedback** (`Assets/Scripts/Combat/CombatFx.cs`, HUD): Partikel-
  Explosionen und Einschlagfunken; im HUD blitzen Trefferpfeile um das Fadenkreuz
  (weiß = Treffer, orange = Abschuss) und oben rechts wird die Abschusszahl gezählt.
- **Kamera** (`Assets/Scripts/Cameras/ChaseCamera.cs`): Verfolgerkamera mit Trägheit,
  teilweisem Mitrollen, Sichtfeld-Erweiterung bei Speed und Zoom beim Zielen.
- **HUD** (`Assets/Scripts/UI/FlightHud.cs`): km/h, Höhe, Schub, GUN-Status, Fadenkreuz
  mit Banklinie (beim Zielen enges Zielkreuz + `AIM`), Warnungen (PULL UP / STALL), Hilfe (`F1`).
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
    Combat/   JetGun
    Cameras/  ChaseCamera
    UI/       FlightHud
  Settings/   URP-Konfiguration (nicht löschen)
```

## Feintuning

Alle Werte sind im Inspector einstellbar (Objekt im Play-Modus anklicken und live ändern):

- **JetFlightModel**: `Pitch Rate`, `Max Bank Angle`, `Max Roll Rate`, `Bank Roll Gain`,
  `Bank To Turn Rate`, `Rotation Response`, `Velocity Align Rate`, `Top Speed`,
  `Max Thrust Acceleration`, `Afterburner Acceleration`, `Gravity Influence`, `Stall Speed`.
- **JetInputReader**: `Auto Throttle Rate`, `Invert Pitch`, Gamepad-Deadzone.
- **JetGun**: `Fire Rate`, `Muzzle Velocity`, `Spread Degrees`, `Tracer Life Time`,
  `Tracer Width`, `Tracer Time`, `Damage Per Round`, `Heat Per Round`,
  `Cooling Per Second`, `Overheat Recovery`, `Reticle Viewport Y`, `Convergence Distance`,
  `Aim Assist Angle`, `Max Aim Range`, `Target Radius`.
- **PracticeTarget**: `Max Health`, `Respawn Delay`, `Flash Duration`, `Hover Amplitude`,
  `Hover Speed`, `Spin Speed` (0 = stehende Ziele), `Spawn Anim Duration`.
- **ChaseCamera**: `Offset`, `Look Ahead`, `Roll Follow`, `Base Fov`, `Aim Fov`,
  `Fov Per Speed`.
- **JetRespawn**: `Spawn Speed`, `Min/Max Altitude`, `World Half Extent`.

## Nächste Schritte (grob)

1. Fluggefühl mit dir abstimmen (Feedback zum Prototyp). – erledigt (v0.2)
2. Ziele & Schaden: Platzhalter-Drohnen, Trefferfeedback, Überhitzung. – erledigt (v0.3)
3. Realismus-Pass: Waffen-Feel (Mündungsfeuer, Rückstoß, Sound), Jet- und Weltgrafik.
4. Baukasten für Jets (Prefab-Teile) + Hangar.
5. Online-Grundlage (FishNet), Gefechtszonen, Strategiekarte.
6. Fraktionen, Eroberung, Missionen, Wingmen, Progression.
