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
