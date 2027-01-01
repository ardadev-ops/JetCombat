# JetCombat

Unity 6000.7.1f1 with URP. Stay on both.

## Skills first (mandatory)
The owner requires the skills in `.claude/skills` (same folder: `.agents/skills`) for every game task. Before you plan, edit or answer:

1. Pick the row below and open the skill. With a skill tool, call it by name. Without one, read `.claude/skills/<name>/SKILL.md` in full.
2. Open the named reference files too.
3. Start your answer with one line: `Skills: <names>`. No such line means the work has not started yet.
4. Work from the skill and do its "Verify" step. Open the skill again when the task changes or after the conversation was compacted.

| Task | Open |
|---|---|
| Light, haze, colour, clouds, water, materials, "looks bad", "more like AAA" | `game-visuals` with `references/renderers.md` and `references/looks.md`, then `shader-programming` for shader code |
| Shader code, shimmer, stripes or moiré | `shader-programming` with `references/effects.md` |
| FPS, stutter | `performance-optimization` |
| Explosions, shake, weapon or hit feel | `game-feel` |
| Camera, motion blur on the jet | `camera-systems` |
| Flight, missiles, rubble, collisions | `physics-tuning`, `unity-physics` |
| Drones and their routes | `game-ai` |
| Terrain, city, noise | `procedural-gen` |
| Sound | `audio-design` |
| HUD, menus | `game-ui-ux` |
| Any C# change | also `unity-csharp-scripting` |
| Input, moving parts, data assets, builds | `unity-input-system`, `unity-animation`, `unity-scriptableobjects`, `unity-build-pipeline` |
| Nothing fits | `router` |

Only the skills in that folder are installed; ignore pointers to others.

## Look changes
Take a picture from the same camera before and after, and look at both yourself. Show both to the owner, who decides whether the change stays.

## Project rules
- Read `docs/TECHNIK.md` before changing code. Its rules win over a skill.
- Code comments in English, documents and answers in German.
- Ported libraries: `docs/BIBLIOTHEKEN.md`. Assets and code must be free and allow redistribution.
