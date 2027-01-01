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
