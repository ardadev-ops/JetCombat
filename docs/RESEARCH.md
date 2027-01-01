# Wissensbasis

Recherche vom 1. Januar 2027.

## Die acht wichtigsten Empfehlungen

**1. Zuerst eine vollständige Mission (Vertical Slice)**
- *Was:* ein kleiner Ausschnitt in fertiger Qualität, vom Start bis zum Ergebnis.
- *Warum:* Er zeigt, ob das Spiel Spaß macht und ob wir es so bauen können.
- *Bei uns:* M1.
- *Sonst:* schöne Welt ohne Grund, weiterzuspielen.
- *Quellen:* [Core Loop und frühe Prototypen](https://www.gamasutra.com:443/design/how-supporting-core-loops-and-early-prototyping-are-key-to-your-game-s-success), [Prototyp und Vertical Slice](https://www.wayline.io/blog/vertical-slice-vs-full-prototype)

**2. Umfang hart begrenzen**
- *Was:* Funktionen einfrieren und streichen statt hinzufügen.
- *Warum:* Das nennen Entwickler unabhängig voneinander am häufigsten.
- *Bei uns:* die Liste „Bewusst später“.
- *Sonst:* viele halbfertige Systeme.
- *Quellen:* [Unity Discussions](https://discussions.unity.com/t/what-are-the-most-common-mistakes-game-developers-make/858701), [Game Developer](https://gamedeveloper.com/design/how-to-bite-off-more-than-you-can-chew-gamedev-novice-advice-)

**3. Früh und oft testen lassen**
- *Was:* anderen beim Spielen zusehen, ohne zu helfen.
- *Warum:* Valve behandelt Spielideen als Hypothesen und Tests als Experimente.
- *Bei uns:* am Ende jedes Meilensteins drei Personen.
- *Sonst:* Probleme fallen erst auf, wenn Änderungen teuer sind.
- *Quelle:* [Valve, GDC 2009](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ValvesApproachToPlaytesting.pdf)

**4. Arcade-Flug mit echter Energie-Entscheidung**
- *Arcade:* sofortige Reaktion, vereinfachte Physik. *Semi-realistisch:* Auftrieb und Anstellwinkel über Kurven. *Simulation:* möglichst genaue Aerodynamik.
- *Empfehlung:* Arcade behalten und nur die tempoabhängige Kurvenrate übernehmen.
- *Warum:* Reaktion zählt hier mehr als Genauigkeit, trotzdem soll Tempo eine Entscheidung sein.
- *Sonst:* Immer Vollgas ist die beste Taktik.
- *Quelle:* [Vazgriz, Flugsimulator in Unity](https://vazgriz.com/346/flight-simulator-in-unity3d-part-1/) (liegt zwischen Ace Combat und DCS)

**5. Gegner sollen interessant sein, nicht perfekt**
- *Was:* begrenzte Angreiferzahl, begrenzte Wahrnehmung, erkennbare Fehler.
- *Warum:* Spieler klagen über endlose Kreiskämpfe mit der KI.
- *Bei uns:* `DroneBrain` erweitern, nicht ersetzen.
- *Sonst:* Kämpfe wirken unfair oder eintönig.
- *Quellen:* [Spielerberichte zu IL-2](https://forum.il2sturmovik.com/topic/52901-will-ai-ever-improve-in-dogfighting), [Angriffs-Token](https://www.strayspark.studio/blog/attack-token-system-ue5-group-combat-that-feels-fair), [Patent zu begrenzter KI-Wahrnehmung](https://patents.google.com/patent/US6763325)

**6. Wetter und Welt müssen das Spiel beeinflussen**
- *Was:* Grafik mit Spielwirkung. Wolken gelten für Spieler und Gegner gleich.
- *Warum:* Der Ace-Combat-Produzent Kono nennt Grafik ohne Spielwirkung schön, aber oberflächlich.
- *Bei uns:* Wolken stören in M2 die Zielaufschaltung.
- *Sonst:* Die Welt bleibt Kulisse.
- *Quelle:* [Interview mit Kono, PSU](https://psu.com/news/ace-combat-7-gameplay-improvements-interview)

**7. Einfache Architektur mit klaren Grenzen**
- *Was:* direkte Referenzen im Inspector, ScriptableObjects für Werte, wenige Ereignisse, Assembly Definitions.
- *Uneinigkeit:* Manche halten Singletons in kleinen Projekten für praktisch, andere warnen vor schwer auffindbaren Fehlern. DI-Frameworks gelten vielen hier als übertrieben.
- *Bei uns:* `JetAudio` und `CombatFx` bleiben vorerst global, neue Systeme nicht.
- *Sonst:* Jede Änderung beschädigt etwas anderes, oder wir bauen nur noch Architektur.
- *Quellen:* [Diskussion zu SOLID](https://discussions.unity.com/t/solid-dependency-inversion-am-i-overengineering/939648), [Unity: Event Channels](https://unity.com/how-to/scriptableobjects-event-channels-game-code), [Unity: größere Projekte](https://unity.com/en/blog/scaling-workflows-lessons-from-medium-to-large-projects)

**8. Erst messen, dann optimieren**
- *Was:* Ausgangswert festhalten, Engpass bei CPU oder GPU finden, danach erneut messen.
- *Bei uns:* 60 FPS bedeuten 16,7 ms pro Bild. Zuerst die Ruckler, nicht den Durchschnitt.
- *Sonst:* Aufwand an der falschen Stelle.
- *Quelle:* [Unity: Profiling](https://unity.com/how-to/best-practices-for-profiling-game-performance)

## 20 Prinzipien

Links stehen bei den Punkten mit eigener Quelle. Der Rest folgt aus den Empfehlungen oben oder ist meine fachliche Einschätzung.

1. Erst Spielspaß, dann Umfang.
2. Immer nur ein großes System gleichzeitig.
3. Das Spiel bleibt nach jedem Schritt startbar.
4. „Fertig“ heißt: im Spiel geprüft, nicht nur kompiliert.
5. Steuerung reagiert sofort.
6. Jede Aktion bekommt Bild und Ton als Antwort. [GDC: Juice It or Lose It](https://gdcvault.com/play/1016789/Juice-It-or-Lose)
7. Effekte dürfen Sicht und Steuerung nie stören.
8. Gefahren werden angekündigt, bevor sie treffen.
9. Spieler und Gegner folgen denselben Regeln.
10. Jede Mission bringt höchstens eine neue Idee.
11. Ein Skript hat eine Aufgabe.
12. Komponenten kombinieren statt tief vererben.
13. Spielwerte gehören in Daten, nicht in den Code. [Unity: ScriptableObjects](https://unity.com/blog/engine-platform/6-ways-scriptableobjects-can-benefit-your-team-and-your-code)
14. Abstraktion erst, wenn es zwei echte Fälle gibt.
15. Häufige Objekte wiederverwenden. [Unity: Speicher](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/performance-memory/managed-memory/optimizing-code-managed-memory)
16. Spiel-UI nicht mit IMGUI bauen. [Unity: UI-Systeme](https://docs.unity.com/en-us/engine/6000.0/manual/uitoolkits/ui-system-compare)
17. Kleine Commits mit einem Thema.
18. Kernregeln mit Tests absichern. [Unity Test Framework](https://unity.com/how-to/automated-tests-unity-test-framework)
19. Ordner und Namen folgen festen Regeln. [Unity: Projektstruktur](https://unity.com/how-to/organizing-your-project)
20. Lizenzen vor dem Einbau prüfen.

## 15 häufige Fehler

**Traf bei uns zu (Stand vor M0)**
1. Zu großer Umfang.
2. Inhalte vor dem Kernspiel.
3. Lange nicht committen.
4. Riesige Skripte.
5. Keine Tests.
6. Dokumentation veraltet.
7. Zu selten Fremde spielen lassen.
8. Zu viele globale Zugriffe.

**Im Blick behalten**

9. Das Lieblingsspiel als erstes Projekt nachbauen. [Unity Discussions](https://discussions.unity.com/t/what-are-the-most-common-mistakes-game-developers-make/858701)
10. Projekte nicht abschließen. (gleiche Quelle)
11. Forenrat blind übernehmen. (gleiche Quelle)
12. Ohne Messung optimieren.
13. Zu früh zu viel Architektur.
14. Perfekte statt spaßige Gegner.
15. Spieler ohne Einführung allein lassen. [DEV Community](https://dev.to/sisidev/5-mistakes-i-made-as-a-beginner-game-developer-k9p)

## Grenzen der Recherche

- Reddit war kaum direkt erreichbar, deshalb zitiere ich von dort nichts.
- GameSpot, ModDB und das Unreal-Interview zu Ace Combat 7 waren gesperrt und sind nicht als Quelle verwendet.
- Zu Ace Combat und Project Wingman fand ich Interviews, aber keine technischen Vorträge.
- Ganz gelesen habe ich Vazgriz, PSU, die beiden Unity-Diskussionen sowie die Unity-Seiten zu größeren Projekten, Profiling, Speicher und UI. Die Valve-Folien habe ich gezielt durchsucht. Die übrigen Links kenne ich nur aus Suchergebnissen.

# Recherche: Realistischere Grafik (1. Januar 2027)

## Wirklich gelesen

| Quelle | Art |
|---|---|
| [Automaton: Himmel von Ace Combat 7](https://automaton-media.com/devlog/report/20190910-101532/) | Vortragsbericht (Japanisch) |
| [GameBusiness: Ace Combat 7](https://www.gamebusiness.jp/article/2019/11/06/16410.html) | Vortragsbericht (Japanisch) |
| [Bandai Namco: Entwicklertagebuch Ace Combat 8](https://en.bandainamcoent.eu/ace-combat/news/ace-combat-8-wings-of-theve-developer-diary) | Hersteller, wenig Technik |
| [UnityVolumetricCloudsURP](https://github.com/jiaozi158/UnityVolumetricCloudsURP) | **Code**, MIT; gezielt gelesen: Render-Graph-Teil, Streuung, Parameter |
| [UnrealEngineSkyAtmosphere](https://github.com/sebh/UnrealEngineSkyAtmosphere) | **Code**, MIT; gezielt gelesen: Atmosphärenwerte |
| [Inigo Quilez: Fog](https://iquilezles.org/articles/fog/) | **Shadercode** |
| [Inigo Quilez: Texture Repetition](https://iquilezles.org/articles/texturerepetition/) | **Shadercode** |
| [Unity 6000.7: Tonemapping-Modi](https://docs.unity.com/en-us/engine/6000.7/manual/post-processing-and-full-screen-effects/urp/tonemapping-modes) und [Einstellungen](https://docs.unity.com/en-us/engine/6000.7/manual/post-processing-and-full-screen-effects/urp/effect-list/tonemapping) | Doku |
| [Unity 6000.7: Motion Blur](https://docs.unity.com/en-us/engine/6000.7/manual/post-processing-and-full-screen-effects/urp/effect-list/motion-blur) | Doku |
| [Google Filament](https://google.github.io/filament/Filament.md.html) | Doku, nur die erste Hälfte (Materialien) |
| [Flight Simulator SDK: Surface Detail](https://docs.flightsimulator.com/html/mergedProjects/How_To_Make_An_Aircraft/Contents/Modelling/Airframe/Texturing/Surface_Detail.htm) | Doku |
| [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) | Lizenz (Kurzfassung) |

**Nur Suchtreffer, nicht als Beleg benutzt:** [Automaton zu Ace Combat 8](https://automaton-media.com/en/news/going-fast-will-feel-realer-than-ever-in-ace-combat-8-thanks-to-new-proprietary-cloud-engine-devs-detail-new-features-and-technology/) (nur die Überschrift war lesbar), [80.lv: Fahrzeuge texturieren](https://80.lv/articles/vehicular-hard-surface-texturing-using-quixel-mixer-part-2), [AgX für ältere Unity-Versionen](https://github.com/unitycoder/AgX-Tonemapping-Unity).
**Gesperrt oder nicht lesbar:** Epic-Interview zu Ace Combat 7 (403), Flight-Simulator-Seite „Dirt and Grime“.

## 1. Was macht das Bild von Ace Combat aus?

**Sagen die Entwickler (AC7):** räumliche Wolken aus 3D-Rauschen statt Billboards wie in Teil 6; Wolken als Spielraum zum Durchfliegen; blauer Himmel durch Rayleigh-Streuung bleibt physikalisch, die Stimmung kommt über Mie-Streuung (Dunst); Dunst als Höhennebel; Nässe über die Rauheit. Die Wolken brauchten anfangs 60 % der GPU-Zeit, nach Optimierung 30–40 %.
**Sagt der Hersteller (AC8):** eigene Wolken-Engine „Cloudly“, Beleuchtung mit Lumen. Keine Zahlen.
**Eigene Einschätzung, kein Beleg:** wenig gesättigter Boden, heller Horizont, dunkler Jet als ruhigster Punkt im Bild, Glanzlicht auf Kanten.

## 2. Volumetrische Wolken für URP

| Weg | Vorteile | Nachteile |
|---|---|---|
| UnityVolumetricCloudsURP (MIT) | ausgereift, zeitliche Glättung, Render Graph vorhanden | über 5.000 Zeilen; 6000.7 nicht zugesichert; überschreibt unser Light Cookie; letzter Commit Mai 2025 |
| Eigener Shader (liegt schon vor) | klein, passt zu Dunst und Wetter, läuft in 6000.7 | keine zeitliche Glättung, feines Korn möglich |
| Bessere Billboards | billig | AC7 hat sie bewusst aufgegeben; beim Durchfliegen flach |
| Mischung: nah räumlich, fern Billboards | spart ferne Schritte | sichtbarer Wechsel, zwei Systeme |

**Wahl:** eigener Shader, dazu drei Qualitätsstufen. Ob das stimmt, entscheidet die Messung **JetWars → Measure Graphics**, die alle drei Wege an denselben Punkten vergleicht.

## 3. Luftperspektive

- Ein linearer Nebel mit einer Farbe hat eine sichtbare Kante und keine Höhe.
- Quilez zeigt Höhennebel mit geschlossener Formel, wärmerer Farbe zur Sonne und getrennter Dämpfung je Farbkanal.
- Hillaire (Epic) trennt **Luft** (Skalenhöhe 8 km, blau) und **Dunst** (1,2 km, farblos). Auch die URP-Wolken oben rechnen mit 8.000 m und 1.200 m.

**Wahl:** beide Schichten mit der geschlossenen Formel. Vorberechnete Tabellen wie bei Hillaire wären genauer, lohnen sich bei einer 10-km-Karte aber nicht. Unser Dunst hatte bisher nur eine Schicht: In großer Höhe wurde die Luft dadurch zu klar.

## 4. Belichtung, Tonemapping, Bloom, Farbe

- **ACES:** filmisch, aber mehr Kontrast und verschobene Farbtöne.
- **Neutral:** ändert wenig, wirkt schnell flach.
- **AgX:** in URP 6000.7 eingebaut. Helle Farben laufen wie auf Film nach Weiß aus; laut Unity gut für starkes Sonnenlicht, ohne Nachbearbeitung etwas matt.

**Wahl:** AgX mit etwas mehr Kontrast und Sättigung. Feste Belichtung statt Automatik, damit Ziele immer gleich hell sind. Zu Bloom fand ich keine belastbaren Zahlen; die Schwelle bleibt so hoch, dass weiße Wände nicht leuchten.

## 5. Jet-Lack

- Filament: Lack ist ein Nichtmetall, Grundfarbe etwa 50–240 sRGB, 4 % Spiegelung, `metallic` nur nahe 0 oder 1.
- Flight Simulator: Schmutz über Rauheit und Normalen, nicht übertreiben, an Düsen auch bei sauberen Jets. Was die Silhouette ändert, gehört ins Modell.

**Wahl:** eigener Lack-Shader. Ruß an den Düsen, Schlieren in Flugrichtung und blanke Kanten hängen an der Position am Jet; eine gekachelte Textur kann das nicht.

## 6. Boden aus 500–3000 m

Quilez beschreibt drei Wege gegen Kacheln: 4, 9 oder 2 Zugriffe je Textur. **Wahl:** der günstige Weg mit 2 Zugriffen, dazu die gemalte Großkarte und zwei Maßstäbe. Das ist im Geländeshader bereits enthalten. Neu kommt ein feuchter Uferstreifen dazu.

## 7. Jet-Modelle

Lizenzen am 1. Januar 2027 über die Sketchfab-Schnittstelle abgefragt, nichts heruntergeladen.

| Modell | Lizenz | Dreiecke | Texturen |
|---|---|---|---|
| [F/A-18E/F Super Hornet, andertan](https://sketchfab.com/3d-models/boeing-fa-18ef-super-hornet-f71e9fea01e24fea9b1b380161d21d38) – **Empfehlung** | CC BY 4.0 | 57.856 | 6, bis 4096 px |
| [Eurofighter EF-2000, andertan](https://sketchfab.com/3d-models/eurofighter-typhoon-ef-2000-84c33660f1824d14babc9267967af865) | CC BY 4.0 | 47.309 | 6, bis 4096 px |
| [JAS 39C Gripen, mgg8](https://sketchfab.com/3d-models/saab-jas-39c-gripen-9245-213bfcc4e9434030942ed99acf0cc98c) | CC0 | 122.628 | 8, bis 2048 px |

**CC BY 4.0** erlaubt Ändern und auch Verkaufen. Pflicht sind Name, Link zur Lizenz und Hinweis auf Änderungen. **CC0** verlangt nichts.
**Grenzen:** Ob die Urheber wirklich alles selbst gebaut haben, kann ich nicht prüfen. Namen, Hoheitszeichen und Staffelabzeichen echter Flugzeuge können eigene Rechte haben; vor einer Veröffentlichung durch unsere Kennung ersetzen.

---

# Flugphysik mit Arcade-Steuerung

Recherche vom 1. Januar 2027 für `turnRealism`, G-Last, Energie, Strömungsabriss und Dampf.

**Gelesen:** [Navy-Handbuch: Corner Speed](https://navyflightmanuals.tpub.com/P-821/Corner-Speed-200.htm), [Virginia Tech: Turning Flight](https://archive.aoe.vt.edu/lutze/AOE3104/turningflight.pdf) (die Formeln sind darin Bilder, den Text konnte ich lesen), [Vazgriz, Teil 1](https://vazgriz.com/346/flight-simulator-in-unity3d-part-1/), [MiGFlug: Dampfkegel](https://migflug.com/afterburner/vapor-cone-explained-white-cloud-not-sound-barrier/), [Ace Combat Wiki: High-G Turn](https://acecombat.wiki.gg/wiki/High-G_Turn).
**Code gelesen:** `Plane.cs` aus Vazgriz' FlightSim (MIT, Unity 2021.3), `AeroSurface.cs` aus [Aircraft-Physics](https://github.com/gasgiant/Aircraft-Physics) (MIT, Unity 2019.4), `JetMovement.cs` aus [ArcadeJetFlightExample](https://github.com/brihernandez/ArcadeJetFlightExample) (MIT, Unity 2017.3), `physics.cpp` aus [Open Horizon](https://github.com/acecombatlover/acecombat), einem Nachbau durch Fans.
**Nur Suchtreffer:** Steam-Foren und Nexus-Mods zu Ace Combat 7, [PC Gamer zu Ace Combat 8](https://www.pcgamer.com/games/action/ace-combat-director-says-ive-been-doing-this-for-30-years-so-i-know-exactly-how-hard-were-going-and-after-playing-it-i-can-confirm-ace-combat-8-goes-extremely-hard/).
**Nicht lesbar:** Epic-Interview zu Ace Combat 7, Vazgriz Teil 3, Wiki-Seite „Stall“.
**Übernommen:** nur Formeln und Ideen, kein Code. Die Physik der Vorbilder läuft über Rigidbody-Kräfte; das hat mit URP nichts zu tun und wäre auch in 6000.7 möglich.

## 1. Tempo, G-Last, Wenderate, Radius
- Waagerechte Kurve mit Last n: `Wenderate = g · √(n² − 1) / v`, `Radius = v² / (g · √(n² − 1))` (Lehrbuchformel).
- **Corner Speed** ist das kleinste Tempo, bei dem die größte erlaubte Last erreicht wird. Darunter begrenzt der Auftrieb, darüber die Festigkeit. Schneller heißt dann weiterer Radius und weniger Grad pro Sekunde (Navy).
- **Momentan** dreht man besser als **dauerhaft**: Die beste Kurve kostet Energie (Navy, Virginia Tech).

**Wahl:** Lastgrenze über dem Tempo als Kurve im Inspector, `(v / 80)²` bis 9 g. Corner Speed ist damit 240 m/s (864 km/h).

## 2. Auftrieb, Anstellwinkel, Widerstand, G-Limiter in Unity
| Weg | Vorteile | Nachteile |
|---|---|---|
| Kräfte je Flügelfläche (Aircraft-Physics) | echter Strömungsabriss | schwer abzustimmen, kann trudeln |
| Kräfte mit Kurven für den Anstellwinkel (Vazgriz) | gut verständlich, G-Limiter skaliert die Eingabe | Drehmomente, die Steuerung wird indirekter |
| Lage direkt rechnen, Grenzen aus Formeln | trudelt nie, sofortige Reaktion | Anstellwinkel nur als Nachlauf der Flugbahn |

**Wahl:** der dritte Weg. Von Vazgriz stammen zwei Ideen: Last aus Tempo mal Drehrate und ein Limiter, der den ganzen Zug verkleinert. Der induzierte Widerstand wächst mit n² und fällt mit v².

## 3. Was nutzt Ace Combat?
- **Belegt (Fan-Wiki, nicht vom Entwickler):** High-G-Turns drehen enger und kosten viel Tempo; zu lange gehalten endet das je nach Flugzeug im Strömungsabriss.
- **Aus Open Horizon (Nachbau):** Drehrate hängt von einer Tempo-Kurve ab, Bremse macht 1,5-fach enger, im Strömungsabriss sinkt die Nase, die Flugbahn folgt der Nase mit Rate 5 pro Sekunde.
- **Vermutung:** keine echte Auftriebsrechnung. Eine Aussage der Entwickler dazu fand ich nicht.

## 4. Masse ohne schwammige Steuerung
Nase sofort, Flugbahn später. Open Horizon nutzt Rate 5, wir hatten 10. **Wahl:** 4,5 pro Sekunde bei Corner Speed, langsamer bei wenig Tempo, schneller bei viel Tempo.

## 5. High-G-Turn, Strömungsabriss, Nachbrenner als Entscheidung
**Wahl:** Mit Bremse enger drehen, aber stark Tempo verlieren. Nur `A`/`D` und Bremse führt bis zur Warnung, mit vollem Zug (`S`) dazu reißt die Strömung nach einigen Sekunden ab. Rütteln und Warnung ab 108 m/s, unter 80 m/s sinkt die Nase, ab 96 m/s fliegt der Jet wieder. Mit Nachbrenner bleibt man schnell, fliegt aber weite Kurven.

## 6. Sichtbare Physik
- Der Dampf entsteht, weil die Luft durch Ausdehnung abkühlt. Bei hartem Ziehen beschlägt die ganze Flügeloberseite, an den Spitzen entstehen lange weiße Seile (MiGFlug).
- Der Kegel kann schon unter Mach 1 entstehen (F-14 bei Mach 0,9) und endet hinten scharf, weil die Stoßwelle die Tropfen trocknet. Er kommt und geht schnell.

**Wahl:** Dampfschichten auf dem Flügel, per Shader zerrissen. Der Kegel erscheint nur beim Beschleunigen durch 325–385 m/s: Unser Jet fliegt mit Vollgas dauerhaft Mach 1, sonst wäre er immer da. Luftfeuchte rechnen wir nicht.

## Welcher Wert für `turnRealism`?
Gerechnet mit den Formeln im Code, Kurve mit `A`/`D`. „Voller Zug“ heißt zusätzlich `S`.

| Tempo | 0 (vorher) | **0,35 (Standard)** | 1 (echt) | 1, voller Zug |
|---|---|---|---|---|
| 120 m/s | 78°/s, 88 m, 16,7 g | **34°/s, 204 m, 7,3 g** | 7°/s, 965 m, 1,8 g | 9°/s, 728 m, 2,2 g |
| 200 m/s | 83°/s, 138 m, 29,6 g | **44°/s, 264 m, 15,5 g** | 13°/s, 876 m, 4,8 g | 17°/s, 661 m, 6,2 g |
| 340 m/s | 83°/s, 235 m, 50,2 g | **41°/s, 474 m, 24,9 g** | 11°/s, 1746 m, 6,8 g | 15°/s, 1317 m, 9,0 g |
| 450 m/s | 83°/s, 311 m, 66,5 g | **37°/s, 692 m, 29,9 g** | 8°/s, 3059 m, 6,8 g | 11°/s, 2308 m, 9,0 g |

**Warum 0,35:** Eine halbe Wende bei 340 m/s dauert gut vier Sekunden statt zwei. Das ist schwer genug, um Masse zu spüren, und eng genug für 9 km Welt und Drohnen, die 40°/s drehen. Bei 1 bräuchte eine volle Kurve ein Drittel der Karte. Messwerte aus Ace Combat habe ich nicht, der Wert ist eine Abwägung und mit dem Regler änderbar.
**G-Anzeige:** Im Arcade-Bereich wird die Kurvenlast durch den Faktor geteilt, um den der Jet enger dreht als ein echter. Ein voller Zug zeigt deshalb 9 g statt 33 g. Bei 1 ist die Anzeige unverändert echt.

---

# Raketen und Explosionen

Recherche vom 1. Januar 2027 für Explosionen, Brände, Raketenrauch, Ton und Kameraerschütterung.

**Gelesen:** [Real Time VFX: Rückmeldung zu einer Explosion](https://realtimevfx.com/t/looking-for-feedback-on-explosion-vfx/29528), [Real Time VFX: Aufbau einer Granatenexplosion](https://realtimevfx.com/t/stylized-frag-launcher-explosion-overwatch-inspiration-breakdown-posted/1894?page=2), [PC Gamer: Explosionen in Spielen](https://www.pcgamer.com/how-great-game-explosions-are-made) (nur der Anfang war lesbar), [Unity: freie Flipbooks](https://unity.com/en/blog/engine-platform/free-vfx-image-sequences-flipbooks), [Unity: Six-Way Lighting im VFX Graph](https://docs.unity3d.com/Packages/com.unity.visualeffectgraph@17.6/manual/six-way-lighting.html), [Unity: Six-Way-Blogartikel](https://unity.com/blog/engine-platform/realistic-smoke-with-6-way-lighting-in-vfx-graph), [Unity: Six Way in URP](https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/built-in/shaders-in-universalrp/prebuilt-shader-graphs-urp/sixway), [Unity: Decal Renderer Feature](https://docs.unity.com/en-us/engine/current/manual/visual-effects/decals/renderer-feature-decal/reference), [GPU Gems 3, Kapitel 23](https://developer.nvidia.com/gpugems/gpugems3/part-iv-image-effects/chapter-23-high-speed-screen-particles), [Feuerball-Formeln (AIDIC, PDF)](https://www.aidic.it/cet/20/82/036.pdf), [The War Zone: Su-25-Abschuss](https://www.twz.com/air/ukrainian-su-25-shoot-down-seen-in-harrowing-onboard-video), [Pixflow: Explosionssound](https://pixflow.net/blog/explosion-sound-effects-a-complete-guide).
**Code gelesen:** `SixWayLighting.hlsl` in URP 17.7 (Unity-Lizenz), [Verzerrungs-Shader von Fewes](https://gist.github.com/Fewes/7d0918c9822bb8e696bb0b1da4b8d3be) (alte Built-in-Pipeline, keine klare Lizenz), Soft-Particle-Code in GPU Gems 3.
**Nur Suchtreffer:** [GDC-Vortrag „Juicing Your Cameras With Math“](https://gdcvault.com/play/1023146/Math-for-Game-Programmers-Juicing), [Anleitung zu Kamerawackeln](https://gamejuice.pages.dev/articles/screen-shake-guide), [Studie zu Ruß aus Sprengstoff](https://www.osti.gov/pages/servlets/purl/1881828).
**Nicht lesbar:** ModDB „Kaboom“, GameDev.net zu FMOD-Explosionen (beide gesperrt).
**Nicht gemacht:** Videos kann ich nicht ansehen. Frage 2 stützt sich auf Texte und Formeln.
**Übernommen:** nur vier Flipbooks von Unity (CC0, laut Blogartikel). Kein fremder Code.

## 1. Schichten und Timing
- Blitz 2–3 Bilder, Druckwelle zuerst, Rauch fast sofort und bis zum Ende. Die Schichten starten nur 2–3 Bilder versetzt (Granaten-Aufbau).
- Schnell starten, dann stark abbremsen. Trümmer in Büscheln statt gleichmäßig in alle Richtungen. Wenige große Rauchballen für die Form, kleine für Details. Das Licht des Blitzes reicht 2–3 Feuerball-Radien weit (Real Time VFX).

**Wahl:** Blitz und Licht 0,09 s, Feuerball 1–1,5 s, Druckwelle 0,4 s, Tropfen 1,5–3,5 s, Trümmer mit Rauch 2–4 s, Wolke 15–30 s.

## 2. Echte Explosionen
- Treibstoff brennt langsam und lässt dunklen, lange hängenden Rauch zurück, Propan brennt schnell und hell (PC Gamer, Chris Judkins). Die schwarze Farbe ist Ruß aus unvollständiger Verbrennung.
- Dauer eines Feuerballs: `t = 0,45 · M^(1/3)` Sekunden, M in kg Treibstoff (AIDIC). Für angenommene 200 kg sind das 2,6 s.
- Abschuss der Su-25: greller Blitz, Funkenregen, Teile brechen ab, der Rumpf brennt heftig, am Ende eine schwarze Rauchsäule. Alles in unter 20 s.
- Am Boden geht die meiste Kraft in einem 45-Grad-Kegel nach oben. Brauner Staub sinkt ab, grauer heißer Rauch steigt (Real Time VFX).

**Wahl:** Luft: runder Feuerball und Funkenregen. Boden: Erdfontäne, Brand und schwarze Säule. Gebäude: heller Betonstaub und Brocken weg von der Wand.

## 3. Rauch beleuchten
| Weg | Vorteile | Nachteile |
|---|---|---|
| Six-Way Lighting | glaubwürdig aus jeder Richtung | braucht passend gebackene Karten, die freien Flipbooks haben keine; gedacht für VFX Graph |
| VFX Graph | sehr viele Partikel auf der GPU | neues Paket, Gameplay-Anbindung und Tests aufwendiger |
| Particle System, Flipbook, Normale aus Form und Helligkeit | nutzt Vorhandenes, im Editor testbar | Licht ist angenähert |

**Wahl:** der dritte Weg. Die Zahl der Partikel bleibt unter 3000, dafür lohnt der VFX Graph nicht. Der Shader überblendet die Einzelbilder, färbt Hitze von Weiß bis Dunkelrot und rechnet Sonne, Himmel und die nächsten Explosionsblitze ein. Bewegungsvektoren enthalten die Flipbooks nicht.

## 4. Weiche Kanten und Overdraw
Soft Particles blenden nahe am Boden aus (GPU Gems). Halbe Auflösung brachte dort 25 → 46 FPS, lohnt sich aber erst bei bildfüllendem Rauch und verträgt sich schlecht mit MSAA und scharfen Trümmern.

**Wahl:** Soft Particles, Ausblenden nahe der Kamera, wenige große Ballen und feste Obergrenzen. Halbe Auflösung erst, wenn die Messung es verlangt.

## 5. Druckwelle, Brandflecken, lange Feuer
- Verzerrung: Hintergrundbild versetzt abtasten. `GrabPass` gibt es in URP nicht, dafür die Opaque Texture, die bei uns schon an ist.
- URP-Decals: `DBuffer` braucht einen zusätzlichen DepthNormal-Durchgang, `Screen Space` rekonstruiert Normalen. Beides kostet immer, auch ohne Brandfleck.

**Wahl:** eigener kleiner Projektions-Shader für höchstens acht Brandflecken. Er liest nur die Tiefentextur und kostet nichts, wenn nichts brennt. Über acht Bränden blendet der älteste weich aus.

## 6. Ton
Knall 2–5 kHz, Druck 40–120 Hz, danach Trümmer und Nachhall. Fern: weniger Höhen, mehr Tiefen, längerer Ausklang (Pixflow).

**Wahl:** vier Schichten (Knall, Druck, Grollen, Trümmer), deren Anteile sich mit der Entfernung verschieben. Die bewusst kurze Verzögerung (höchstens 0,6 s) bleibt.

## Kamera
Gängig ist ein Wert von 0 bis 1, der schnell abklingt und **quadriert** wirkt: kleine Treffer kaum, große deutlich (nur Suchtreffer). **Wahl:** genau das. Bewegt werden Position und Rollwinkel, nie die Blickrichtung, damit das Zielen stabil bleibt.

---

# Recherche: Sound (1. Januar 2027)

## Wirklich gelesen
- [Reissad, Pressetext zu „Locked & Loaded“](https://www.gamespress.com/Reissad-Studio-Releases-Locked-and-Loaded-Update-For-Ultra-Realistic-F)
- [dtgre, Zusammenfassung des Updates](https://www.dtgre.com/2026/09/bodycam-locked-loaded-guide-whats-new-v08-what-changed.html) und [Tech Times zum Entwicklervideo](https://www.techtimes.com/articles/324962/20260819/bodycam-v08-devlog-stress-driven-reloads-lead-locked-loaded-overhaul.htm)
- [Splice, Waffensounds in Schichten](https://splice.com/blog/design-weapon-sound-video-games/)
- [Violet Recording, Waffensounds für Spiele](https://violetrecording.com/how-to-design-weapon-sounds/)
- [Designing Sound, HDR-Audio in Wwise](https://designingsound.org/2013/06/21/finding-your-way-with-high-dynamic-range-audio-in-wwise/)
- [Maher, AES 2010, Schüsse und Reflexionen](https://nios.montana.edu/rmaher/publications/maher_aes_1011_8494.pdf) (Auszüge)
- [Meta, Raumklang-Grundlagen](https://developers.meta.com/vr/design/audio-intro-env-modeling/)
- [Unity 6000.7, Audio Mixer](https://docs.unity.com/en-us/engine/6000.7/manual/audio/mixer/overview)
- **Mit Code:** [Unity 6000.7, `OnAudioFilterRead`](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/monobehaviour/onaudiofilterread)
- **Mit Code:** [CPU-Raytracing-Reverb](https://github.com/AlbertMadrenys/CPU-Raytracing-Reverb) (MIT, `AudioRaycasterARF.cs`; als Idee genutzt, kein Code übernommen)
- [Sonniss, Lizenz des GDC-Pakets](https://sonniss.com/gdc-bundle-license/)

**Nur als Suchtreffer oder nicht lesbar:** DICE-Vortrag zu HDR-Audio (Folien ohne Text, EA-Seite 404), Gun Design Chatlog (Bezahlschranke), Steam-Notizen zu Bodycam. Anhören konnte ich nichts.

## 1. Warum klingt Bodycam so echt?
- **Aussage des Studios (Pressetext):** neue echte Aufnahmen, verbesserte Mischung, Knalle und Vorbeiflüge von Kugeln, Druckwellen der Umgebung.
- **Nur aus Berichten:** „Organic Reverb“ wertet die Umgebung in Echtzeit aus; das Team habe untersucht, wie Schüsse durch ein Bodycam-Mikrofon klingen. Wie das technisch geht, sagt keine Quelle.
- **Meine Vermutung:** Ein kleines Mikrofon übersteuert. Diese Verdichtung klingt für uns nach „laut und echt“.
- **Wahl:** echte Aufnahmen, leichte Sättigung und eine Umgebung, die antwortet. Das System selbst ist nicht öffentlich.

## 2. Was macht einen Klang knackig?
- Anschlag ohne Körper klingt dünn, Körper ohne Anschlag dumpf (Violet). Dazu kurzer Bass; bei Schnellfeuer müssen die Schichten kurz sein.
- Sättigung nach dem Mischen verbindet die Schichten. Starke Kompression der Summe nimmt die Dynamik.
- **Eigene Messung:** Unsere alte Explosion brauchte 19,5 ms bis zum halben Spitzenpegel, der erste Schuss 3,9 ms. Das erklärt den flachen Eindruck. Neu: 0,1 bis 0,4 ms.

## 3. Schichten und Entfernung
- Körper, Mechanik, Nachhall, Druck und Bass, je 2 bis 4 Varianten (Splice). Für fern eigene Aufnahmen: wenig Anschlag, weniger Höhen, langer Ausklang (Violet).
- **Wahl:** drei fertige Mischungen (nah, mittel, fern) weich überblendet, dazu Bass und Trümmer einzeln. Spart Stimmen gegenüber fünf Schichten je Entfernung.

## 4. Knall im Freien
- Der Mündungsknall selbst dauert meist unter 3 ms. Was danach kommt, ist überwiegend Reflexion und Nachhall (Maher). Der Überschallknall der Kugel kommt vor dem Mündungsknall an.
- Ein Echo kommt nach 2 × Abstand ÷ 343 m/s zurück. In 500 m Abstand sind das 2,9 s.
- **Für den Jet:** Hoch oben fehlt fast jede Reflexion. Die Wucht muss dort aus Anschlag und Bass kommen.
- **Wahl:** echte Laufzeit, aber höchstens 1,1 s, sonst gehört das Echo gefühlt nicht mehr zum Schuss.

## 5. Umsetzung in Unity
| Weg | Vorteil | Nachteil |
|---|---|---|
| Audio Mixer | Ducking, Hall, Kompressor fertig | keine offene Schnittstelle zum Anlegen per Code; müsste von Hand gebaut werden |
| `AudioReverbFilter` mit Strahlen | günstig | Raumhall, passt schlecht ins Freie |
| **Echo-Aufnahmen, gesteuert durch Strahlen** | klingt nach Stadt oder Tal, kostet nur Stimmen | Übergänge sind geschätzt |
| **Eigener Begrenzer auf dem Hörer** (`OnAudioFilterRead`) | Summe übersteuert nie, testbar | eigener Code auf dem Audio-Thread, nicht für Web |

**Wahl:** die beiden fetten Zeilen. Ein Strahl nach unten und vier zur Seite, fünfmal pro Sekunde, reichen. HDR-Audio nur als Idee: Lautes schiebt Leises kurz weg, nur wenige Klänge dürfen das.

**Verzögerung:** bleibt bei 1000 m/s und höchstens 0,6 s. Echt wären 340 m/s, dann käme der Knall aus 600 m erst nach 1,8 s, und der Abschuss würde sich nicht mehr verbunden anfühlen.

## 6. Aufnahmen und öffentliches Repository
CC0 erlaubt die Weitergabe als Datei. Sonniss verbietet sie ausdrücklich, auch für bearbeitete Töne. Alle Quellen: `docs/AUDIO_LIZENZEN.md`.

## Nachtrag: viele Explosionen kurz hintereinander (v0.26)
Keine neuen Quellen, nur eigene Messung mit dem Mischcode des Spiels. Ein Abschuss besteht seit v0.25 aus bis zu neun Explosionen. Weil jede die folgenden leiser machte, lag das Auseinanderbrechen in 250 m Abstand bei -10,8 dB, der erste Treffer bei -8,3 dB. Kleine Explosionen zählen jetzt weniger (Lautheit im Quadrat), danach sind es -8,8 dB. Das folgt der HDR-Idee von oben: Wichtiges schiebt Unwichtiges weg, nicht umgekehrt.

# Gewaltige Explosionen (Fortsetzung, 1. Januar 2027)

Ergänzt den Abschnitt „Raketen und Explosionen“. Schichten, Rauchlicht, weiche Kanten und Brandflecken stehen dort. Hier geht es um die zwei offenen Fragen: das scharfe Feuer und das Spüren.

**Gelesen:** [Loronso: Explosionen für Unreal](https://loronsodev.github.io/posts/explosion-fx), [Simon Schreibt: Atompilz in Fallout 4](https://simonschreibt.de/gat/fallout-4-the-mushroom-case), [WebGPU Volumetric Explosion, Quellcode](https://github.com/makieew/webgpu-volumetric-explosion) (`EAMRenderer.wgsl`, `worley.wgsl`), [NVIDIA: Volumetric Explosion Effects (PDF)](https://developer.download.nvidia.com/assets/gamedev/docs/VolumetricExplosionEffects.pdf), [Xbox Accessibility Guideline 118](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/118), [URP Distortion, Handbuch](https://lukaschod.github.io/urp-distortion-docs/manual/index.html), [Ravenwhisp: Haptik-System](https://ravenwhisp.github.io/Ravenwhisp/blog/haptics-system-deep-dive), dazu der URP-Quellcode im Projekt (`UniversalRendererRenderGraph.cs`).

**Nur Suchtreffer:** [GDC: Juicing Your Cameras With Math](https://gdcvault.com/play/1023146/Math-for-Game-Programmers-Juicing), [Realistic Volumetric Explosions in Games (Dunn)](https://www.taylorfrancis.com/chapters/edit/10.1201/b18805-8/4-realistic-volumetric-explosions-games-alex-dunn), [Fire FX in Unity](https://unity.com/cn/blog/real-time-fluid-simulation-fire-vfx-ignitement-breakdown).

## Blumenkohl-Struktur des Feuers

| Weg | Gut | Schlecht |
|---|---|---|
| Flipbook aus einer Simulation | echte Bewegung, billig | ein Blatt mit 2048 px hat nur 256 px je Bild (Loronso). Ein 150 m großer Feuerball wird unscharf. Unsere Flipbooks haben rund 200 px und keine Bewegungsvektoren. |
| Farbverlauf nach Hitze und Alter | Feuer wird sauber zu Ruß (Fallout 4) | ändert die Form nicht |
| Simuliertes Volumen plus Rauschen | echte Tiefe (WebGPU-Projekt: Dichte und Hitze mit Worley-Rauschen) | viele feste Schritte, große 3D-Texturen, keine Lizenz im Repo |
| Kugel, deren Oberfläche Worley-Zellen ausbeulen, per Raymarching | scharf in jeder Größe, von allen Seiten echt, nie zweimal gleich | teuer, wenn sie das Bild füllt |

**Wahl:** der letzte Weg für das Feuer, die vorhandenen Flipbooks für den Rauch danach. Runde Worley-Beulen mit engen Fugen sind genau die Form aus Bild 9. Die Textur dafür gibt es schon (`T_CloudNoise`, drei Zellgrößen in einem Zugriff). Weil das Feuer eine feste Oberfläche hat, springt der Strahl in wenigen Schritten dorthin, statt ein Volumen gleichmäßig abzutasten. Code habe ich nicht übernommen, nur das Prinzip.

## Explosionen körperlich spüren

- **Zusammenspiel:** Kamera, Vibration, Bildeffekte und Ton gehören zusammen (PC Gamer, im Abschnitt oben).
- **Vibration:** schneller Anschlag, exponentielles Ausklingen mit langem Schwanz. Größere Explosionen klingen länger, nicht nur stärker. Mehrere werden addiert und begrenzt (Ravenwhisp).
- **Blitze:** Als riskant gelten mehr als drei pro Sekunde auf etwa 20 % des Bildes oder mehr. Gesättigtes Rot ist schon bei kleineren Sprüngen kritisch (Xbox 118). **Wahl:** höchstens drei Blitze pro Sekunde, warmweiß statt rot, abschaltbar.
- **Zeitpunkt:** Der Blitz kommt sofort. Stoß, Vibration und Knall kommen zusammen, mit der vorhandenen Verzögerung von höchstens 0,6 s. Das ist unsere Entscheidung, Zahlen dazu habe ich nicht gefunden.

## Druckwelle über Wolken und Rauch

`Opaque Texture` enthält nichts Durchsichtiges. Im URP-Quellcode läuft unser Wolken-Pass (`AfterRenderingSkybox`) aber **vor** der Kopie: Die Wolken sind darin enthalten, nur der Rauch fehlt. Ein eigener Verzerrungs-Pass nach allem Durchsichtigen (URP Distortion, ab Unity 6) würde auch Rauch verzerren, braucht aber ein fremdes Paket ohne angegebene Lizenz.

**Wahl:** Die Welle verzerrt Landschaft und Wolken, ein sichtbarer weißer Dunstring liegt darüber, und Rauch in der Nähe wird im Shader wirklich weggedrückt.

# Grafik-Stufe 1: weiße Flecken mit schwarzem Kern (1. Januar 2027)

## Wirklich gelesen
- [Unity HDRP: Propagating NaNs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/Post-Processing-Propagating-NaNs.html): Bloom verteilt den Fehler nur, die Quelle muss behoben werden.
- [Microsoft: `pow`](https://learn.microsoft.com/en-us/windows/win32/direct3dhlsl/dx-graphics-hlsl-pow): negative Basis ergibt NaN.
- [Microsoft: Floating-point rules](https://learn.microsoft.com/en-us/windows/win32/direct3d11/floating-point-rules): Ist bei `min` oder `max` ein Wert NaN, kommt der andere heraus.
- [Microsoft: Rasterization Rules](https://learn.microsoft.com/en-us/windows/win32/direct3d11/d3d10-graphics-programming-guide-rasterizer-stage-rules): Mit MSAA werden Werte extrapoliert, wenn die Pixelmitte außerhalb des Dreiecks liegt.
- [Unity URP: Kamera](https://docs.unity.com/en-us/engine/6000.0/manual/cameras/urp/camera-components-reference/camera-component-reference): `Stop NaNs` malt den Pixel schwarz, ist teuer und nur als letzter Ausweg gedacht.
- [Unity: Frame Debugger](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/graphics-performance-profiling/profiling/frame-debugger-window): Schritt für Schritt durch alle Zeichenbefehle.
- [Unity-Forum: Black flickering screen and bloom](https://discussions.unity.com/t/black-flickering-screen-and-bloom/820628): gleiche Diagnose, keine bestätigte Ursache.
- [MJP: MSAA overview](https://therealmjp.github.io/posts/msaa-overview): ein Shader-Aufruf je Pixel, ausgewertet in der Pixelmitte.
- Code: [`Bloom.shader`](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Shaders/PostProcessing/Bloom.shader), dazu `StopNaN.shader`, `Common.hlsl` und die MSAA-Wahl in `UniversalRenderPipelineCore.cs` aus dem installierten URP-Paket.

Nur Suchtreffer: [Stack Overflow: MSAA and vertex interpolation cause out of range values](https://stackoverflow.com/questions/63893458/msaa-and-vertex-interpolation-cause-out-of-range-values) (ließ sich nicht öffnen).

## Ursache
1. Das Flammennetz endet bei `along = 1`. Am Rand rechnet MSAA darüber hinaus, zum Beispiel 1,02.
2. `Exhaust.shader` rechnete `pow(1.0 - along, 1.7)`. Aus der negativen Basis wird NaN.
3. Bloom rechnet `min(ClampMax, color)`. Aus NaN wird der höchste erlaubte Wert, rund 65.000: der weiße Fleck. Der Pixel selbst bleibt schwarz.

Nachgestellt auf der Grafikkarte mit demselben Netz und derselben Formel, 4x MSAA, 3000 Blickwinkel: **vorher 1082 mit ungültigen Pixeln, nachher 0**. Der höchste gültige Wert sank von 16.376 auf 13. Auf den automatischen Bildern war nie etwas zu sehen, weil deren Zielbild kein MSAA hatte.

## Lösungen im Vergleich
| Weg | Vorteil | Nachteil |
|---|---|---|
| Wert im Shader begrenzen (**gewählt**) | behebt die Ursache, kostet praktisch nichts | muss man bei jedem neuen Shader beachten |
| `centroid` beim Interpolieren | keine Extrapolation | Werte springen an Kanten, Ableitungen werden ungenau |
| `Stop NaNs` | fängt alles ab | kostet Leistung, versteckt Fehler, schwarzer Pixel bleibt |

Zusätzlich begrenzt: `HeatHaze.shader` an derselben Stelle und der Himmel genau gegenüber der Sonne.

# Zerstörung, Stufe 1: Die Welt reagiert (1. Januar 2027)

## Wirklich gelesen
- **Mit Code:** [GPU Gems 3, Kapitel 16 (Crysis-Vegetation)](https://developer.nvidia.com/gpugems/gpugems3/part-iii-rendering/chapter-16-vegetation-procedural-animation-and-shading-crysis): Pflanzen biegen sich im Vertex-Shader um ihren Fuß. Explosionen sind dort örtliche Windquellen.
- **Mit Code:** [clicktorelease: Vertex displacement with a noise function](https://www.clicktorelease.com/blog/vertex-displacement-noise-3d-webgl-glsl-three-js/): Dasselbe Rauschen bestimmt Form und Farbe des Feuerballs, ein Verlauf von dunkel nach hell macht daraus Feuer.
- [Simon Trümpler: The Mushroom Case](https://simonschreibt.de/gat/fallout-4-the-mushroom-case): Fallout 4 färbt graue Rauchbilder über einen Farbverlauf, der vom Alter abhängt.
- [unity-mesh-fracture](https://github.com/sinanata/unity-mesh-fracture) (MIT, Unity 6, URP): Bruchstücke vorab berechnen, jedes ist ein eigenes Objekt.
- [OpenFracture](https://github.com/dgreenheck/OpenFracture) (MIT): braucht geschlossene Meshes mit einem Material.
- [SideFX: Realtime Destruction Techniques](https://www.sidefx.com/tutorials/realtime-destruction-techniques/) (nur die Übersichtsseite): grob simulieren, fein darstellen, Trümmer als Vertex-Animation abspielen.
- [Game Developer: Creating fully destructible cities](https://gamedeveloper.com/design/creating-fully-destructible-cities-while-maintaining-60fps): Blöcke von 5 m mit Gelenken. Feinere Blöcke kosten in der dritten Potenz.
- [80.lv: BeastLink](https://80.lv/articles/beastlink-devs-detail-the-tech-behind-its-massive-kaiju-destruction-with-millions-of-dynamic-pieces): Millionen Teile über die Grafikkarte, mit eigener Engine-Anpassung.
- [Unity: Forward+](https://docs.unity.com/en-us/engine/6000.0/manual/render-pipelines/universal-render-pipeline/introduction/urp-concepts/rendering-paths/forward-rendering-paths): keine Grenze pro Objekt, Licht wird je Bildkachel zugeteilt.
- [Beck et al. 2003: Sprengung eines Hauses mit 22 Stockwerken](https://metabunk.org/attachments/the-impact-of-a-building-implosion-on-airborne-particulate-matter-in-an-urban-community-pdf.18280): Die Staubwolke zog mit etwa 2,5 m/s, also so schnell wie der Wind.
- [DNA EM-1, Kapitel 15: Blast and fire damage to forests](https://archive.org/download/DnaEm1CapabilitiesOfNuclearWeapons/ADA955399%20Capabilities%20of%20nuclear%20weapons%20DNA-EM-1%20revised%201978%20Blast%20and%20fire%20damage%20to%20forests.pdf): Schadensstufen von abgebrochenen Kronen bis zu 90 % entwurzelten Bäumen.
- [Office of Technology Assessment: Blast](https://atomicarchive.com/resources/documents/effects/ota/chapter-2-2-2.html): Der Wind hinter der Druckwelle zerstört die Bäume, nicht der Druck selbst.

**Nicht lesbar (Abruf gesperrt):** [GameDev.net: Buildings destruction for RTS games](https://gamedev.net/tutorials/programming/graphics/buildings-destruction-for-rts-games-r6036), HowStuffWorks zu Sprengungen, ModDB zu volumetrischen Explosionen.
**Nur Suchtreffer:** Radio Viscera (Schadenstextur pro Wand), Alex Dunn „Realistic Volumetric Explosions“, GDC-Vortrag zur Vegetation von Horizon.

## Antworten und Wahl
| Frage | Möglichkeiten | Wahl und Grund |
|---|---|---|
| 1. Häuser zerbrechen | Bruchstücke als Objekte (flexibel, teuer), Physikblöcke (echt, sehr teuer), Ausschneiden im Shader (billig, grob) | Für Stufe 2: Shader plus wenige Bruchstücke aus einem Pool. Beide Unity-Werkzeuge erwarten einzelne, geschlossene Häuser, unsere stecken zu hunderten in einem Mesh. |
| 2. Echter Einsturz | Reihenfolge, Staub | Nur teilweise belegt: Staub zieht danach mit dem Wind. Ablauf und Tempo werden in Stufe 2 geklärt. |
| 3. Schäden speichern | Textur über die ganze Welt (ein Zugriff, aber 4 m grob und ohne Höhe), Liste im Shader (genau, aber 128 Prüfungen pro Pixel), **Liste plus Raster** | Liste mit 128 Einträgen und ein Raster mit 96 x 96 Zellen, je Zelle bis zu 8 Einträge. Genau, mit Höhe, und heile Gegenden kosten einen Zugriff. |
| 4. Feuer mit Tiefe | Flipbooks, Raymarching, Farbrampe nach Alter oder nach Tiefe | Vorhandenes Raymarching, aber Farbe nach Tiefe der Fugen und zusätzliches feines Rauschen. |
| 5. Feuerschein | Unity-Lichter (fallen quadratisch ab, in 250 m unsichtbar), eigene weiche Abnahme im Shader | Beides: Unity-Licht für den Jet, eigener Feuerschein für Boden, Häuser, Bäume. Ohne Schattenwurf, das ist der Preis. |
| 6. Bäume, Staub | Physik je Baum (zu teuer), Vertex-Shader | Vertex-Shader: Stämme fallen vom Zentrum weg, weiter außen biegen sie sich mit der Druckwelle. Autos kommen in Stufe 2. |

Übernommen wurde nur das Prinzip, kein fremder Code und keine fremden Dateien.

# Spielzeug-Look, Schritt 1: Feuerball, Druckwelle, Bildfehler (1. Januar 2027)

## Wirklich gelesen
- **Mit Code:** [Inigo Quilez: smooth minimum](https://iquilezles.org/articles/smin/): verschmilzt mehrere Formen weich zu einer. Derselbe Mischwert blendet auch Farbe und Alter.
- **Mit Code:** [webgpu-volumetric-explosion](https://github.com/makieew/webgpu-volumetric-explosion) (`EAMRenderer.wgsl`) mit [Aufsatz der Universität Ljubljana](https://lgm.fri.uni-lj.si/wp-content/uploads/2025/09/244517635.pdf): Dichte und Hitze getrennt, Rauschen in beiden, Farbe über einen Verlauf, Strahl sammelt Farbe und Deckung. Ich habe keine Lizenzdatei gefunden, deshalb kein Code daraus.
- **Mit Code:** [wallisc: Volumetric Rendering Part 2](https://wallisc.github.io/rendering/2020/05/02/Volumetric-Rendering-Part-2.html): große Schritte bis zur Form, darin kleine Schritte mit Beer-Lambert, Dichte wächst mit der Tiefe.
- [Unity 6000.7: RenderMeshInstanced](https://docs.unity.com/en-us/engine/6000.7/script-reference/unityengine/graphics/rendermeshinstanced): zeichnet „für das aktuelle Bild“.
- [Wikipedia: Condensation cloud](https://en.wikipedia.org/wiki/Condensation_cloud): Weißer Nebel entsteht nur in feuchter Luft und nur kurz.
- Fotos zum Vergleich, nicht im Projekt: [Wall of Fire, US Navy](https://commons.wikimedia.org/wiki/File:US_Navy_021026-N-0000G-020_Wall_of_Fire_pyrotechnic_demonstration.jpg) und [Simulated Napalm Airstrike](https://commons.wikimedia.org/wiki/File:Simulated_Napalm_Airstrike.jpg) (beide gemeinfrei), [Avalon](https://commons.wikimedia.org/wiki/File:Avalon_explosion_at_air_show-1_(8526559324).jpg) (CC BY-SA 2.0).

## Wahl
| Problem | Wahl und Grund |
|---|---|
| Braune Seile | Im Play Mode nicht vorhanden. Rechnen und Zeichnen getrennt, das Werkzeug zeichnet die Brocken als ein festes Netz. |
| Einzelne Kugeln | Alle Bälle einer Explosion in einem Kasten, verschmolzen mit `smin` (eigene Umsetzung der Formel). |
| Lava | Erst überall Weiß bis Orange, dann Ruß außen und Glut in den Fugen, wie auf den Fotos. Rand als Gas statt als Schnittkante. |
| Glaskugel | Fast nur Verzerrung. Nebel in Fetzen und nach einem Bruchteil der Zeit weg. |

# Spielzeug-Look, Schritt 2: Licht, Schatten, Farbe (1. Januar 2027)

## Wirklich gelesen
- **Mit Code:** [Inigo Quilez: Fog](https://iquilezles.org/articles/fog/): Dunst hat zwei Teile, Abschwächung und zugefügtes Licht, je Farbkanal eigene Werte.
- **Mit Code:** `LutBuilderHdr.shader` und `ColorUtils.cs` aus dem installierten URP 17.7: Reihenfolge der Farbkorrektur. Die vierte Zahl der Farbräder ist zusätzliche Helligkeit, kein Alpha.
- [Unity: Shadow cascades](https://docs.unity3d.com/6000.3/Documentation/Manual/shadow-cascades.html): Stufen helfen gegen grobe Schatten nahe der Kamera.
- [Unity 6000.7: Shadows Midtones Highlights](https://docs.unity3d.com/Manual/urp/Post-Processing-Shadows-Midtones-Highlights.html): Schatten und Lichter getrennt färben.

## Wahl
| Thema | Wahl und Grund |
|---|---|
| Schatten | 7000 m, nahe Stufen unverändert. Nur die letzte wird gröber. |
| Dunst | Strecke `d² / (d + 3000)`: 3 km zählen wie 1,5 km, 20 km wie 17,4 km. Ohne Kante, anders als der alte Abzug von 250 m. |
| Farbstimmung | `Shadows Midtones Highlights` statt `Split Toning`, weil es linear rechnet und die Helligkeit bleibt. |
| Wiesen | etwas weniger Sättigung nur im Grün, über `Hue vs Sat`. |

# Spielzeug-Look, Schritt 3: Sonnenstrahlen (1. Januar 2027)

## Wirklich gelesen
- **Mit Code:** [CristianQiu: Unity-URP-Volumetric-Light](https://github.com/CristianQiu/Unity-URP-Volumetric-Light) (MIT), `VolumetricFog.hlsl` und `DepthAwareUpsample.hlsl`: versetzter Start je Pixel, Schattenkarte je Schritt, Hochrechnen nach Tiefe. Nebel nur bis zu einer festen Entfernung.
- **Mit Code:** [Alexandre Pestana: Volumetric Lights](https://www.alexandre-pestana.com/volumetric-lights/): wenige Schritte, 4 × 4 geordneter Versatz, Glätten und Hochrechnen mit Tiefe.
- [GPU Gems 3, Kapitel 13](https://developer.nvidia.com/gpugems/gpugems3/part-ii-light-and-shadows/chapter-13-volumetric-light-scattering-post-process): Strahlen als reiner Bildeffekt. Sie flackern, sobald Hindernisse den Bildrand kreuzen.

## Wahl
| Thema | Wahl und Grund |
|---|---|
| Verfahren | Schritte durch unseren Dunst statt Bildeffekt: kein Flackern am Bildrand. Keine zweite Nebelschicht, kein fremder Code. |
| Wolkenschatten | Karte mit 512 × 512 Punkten für 48 km, jedes Bild neu aus den echten Wolken. Ein Zugriff je Schritt. Wolken gelten als dünne Schicht mit Löchern, deshalb zeigen Strahlen immer zur Sonne. |
| Auflösung | ein Viertel, 24 / 18 / 12 Schritte nach Wolkenqualität, fester Versatz im 4 × 4-Block, der danach genau gemittelt wird |
| Dichte Decke | zählt bei Bedeckt und Sturm als dünner, sonst käme kein Strahl durch |

# Spielzeug-Look, Schritt 4: Spiegelung im Wasser (1. Januar 2027)

## Wirklich gelesen
- **Mit Code:** [Boat Attack, `PlanarReflections.cs`](https://github.com/Verasl/BoatAttack/blob/master/Packages/com.verasl.water-system/Scripts/Rendering/PlanarReflections.cs): zweite Kamera in `beginCameraRendering`, kleineres Bild, keine Schatten, gröbere LODs. Nutzt noch das veraltete `RenderSingleCamera`.
- **Mit Code:** [Unity-Handbuch: Render Requests in URP](https://docs.unity3d.com/6000.5/Documentation/Manual/urp/User-Render-Requests.html): heutiger Weg über `SingleCameraRequest` und `SubmitRenderRequest`.
- **Mit Code:** URP-Quelltext dieser Unity-Version: `UniversalRenderPipeline.cs` (Kameras vom Typ `Reflection` ohne `render scale`) und `ScreenSpaceReflectionRendererFeature` (Screen Space Reflection ist fertig dabei).
- [Steven Cannavan: URP_ScreenSpacePlanarReflections](https://github.com/Steven-Cannavan/URP_ScreenSpacePlanarReflections), nur die Beschreibung: Spiegelung aus dem fertigen Bild, mit Lücken, die weichgezeichnet werden müssen.

Die Threads im Unity-Forum ließen sich nicht automatisch öffnen und sind nur aus Suchergebnissen bekannt.

## Wahl
| Thema | Wahl und Grund |
|---|---|
| Verfahren | Spiegelkamera. Screen Space Reflection ist billiger, zeigt aber nur, was im Bild ist: Türme über dem Bildrand fehlen. Getestet nur für feste Dinge (`OpaquesOnly`), nicht mit Explosionen. |
| Kamera | echte Kamera unter dem Wasser statt Spiegelmatrix, Dreiecke behalten ihre Vorderseite |
| Himmel | bleibt im Spiegelbild leer, der Wasser-Shader rechnet ihn wie bisher |
| Wellen | verschieben das Spiegelbild, vier Abtastungen ziehen es nach oben auseinander |

# Spielzeug-Look, Schritt 5: Stadt und Oberflächen (1. Januar 2027)

## Wirklich gelesen
- **Mit Code:** [Ben Golus: Pristine Grid](https://gist.github.com/bgolus/d49651f52b1dcf82f70421ba922ed064): Linien, die feiner als ein Pixel werden, gehen in ihren Durchschnitt über.
- [Muñoz u. a. 2015: Far-LoD](https://diglib7.eg.org/bitstream/handle/10.2312/udmv20151341/001-006.pdf): Anteil des freien Himmels in großen Städten, aus den Dächern ringsum je Rasterzelle.
- **Mit Code:** Quelltext von URP/Core dieser Unity-Version, `CommonMaterial.hlsl`: `GeometricNormalFiltering` nimmt Glanz zurück, wo sich die Fläche im Pixel stark krümmt.
- [Google Filament](https://github.com/google/filament), `surface_shading_lit.fs`: nur der Aufruf derselben Technik, nicht ihre Umsetzung.

## Wahl
| Thema | Wahl und Grund |
|---|---|
| Zickzack | gröbere Mip-Stufe ab 4,5 Pixel je Stockwerk, keine zusätzlichen Texturzugriffe |
| Straßenschluchten | Dachhöhe und Abstand je Eckpunkt, Formel je Pixel. Wände müssen dafür nicht unterteilt werden. |
| Oberflächen | selbst gemalt statt Fotos von ambientCG: passt zu den vorhandenen Fassaden, keine fremden Dateien |
