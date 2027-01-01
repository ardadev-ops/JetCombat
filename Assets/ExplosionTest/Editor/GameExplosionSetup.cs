using System.IO;
using System.Text.RegularExpressions;
using JetWars.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>
    /// Switches the simulated explosions on and off for the flight scene. Instead of replacing
    /// ExplosionDirector.cs, which may hold newer work of the owner, it adds a few lines to it and can take them out again.
    /// </summary>
    internal static class GameExplosionSetup
    {
        private const string Title = "JetWars", Folder = ExplosionTestScene.Root + "Resources", FlightScene = "Assets/Scenes/FlightPrototype.unity";
        private const string Director = "Assets/Scripts/Combat/Explosions/ExplosionDirector.cs";

        private const string Layers = "Assets/Scripts/Combat/Explosions/FxLayers.cs", Towers = "Assets/Scripts/Combat/Explosions/SmokeTowers.cs";

        private const string Ask = "{0}// Simulated fire and smoke, if installed. What is left over comes from the particles.{1}"
            + "{0}ExplosionProfile rest = BlastPainter.Paint?.Invoke(p, position, normal, velocity, _lights, _devastation.Craters);{1}"
            + "{0}if (rest != null) p = rest;{1}";
        private static readonly Regex Start = new Regex(@"^([ \t]*)ExplosionProfile p = _byKind\[\(int\)kind\];[ \t]*(\r?\n)", RegexOptions.Multiline);
        private static readonly Regex Fire = new Regex(@"^([ \t]*)(_fx\.Fireballs\(p,)", RegexOptions.Multiline);
        private static readonly Regex Asked = new Regex(@"^[ \t]*// Simulated fire and smoke, if installed\.[^\n]*\n[^\n]*BlastPainter\.Paint[^\n]*\n[^\n]*if \(rest != null\) p = rest;[^\n]*\n", RegexOptions.Multiline);

        /// <summary>One line at the start of a method that refuses impossible numbers.</summary>
        private static readonly Guard[] Guards =
        {
            new Guard(Layers, @"^([ \t]*)public void Emit\(FxLayer layer, Vector3 position, Vector3 velocity, float size, float lifetime, Color color\)[ \t]*(\r?\n)[ \t]*\{[ \t]*\r?\n",
                "if (!BlastPainter.Allows(position, velocity, size, lifetime)) return;"),
            new Guard(Towers, @"^([ \t]*)public void Raise\(Vector3 foot, float height, float life, Color color\)[ \t]*(\r?\n)[ \t]*\{[ \t]*\r?\n",
                "if (!BlastPainter.AllowsTower(foot, height)) return;"),
        };

        internal sealed class Guard
        {
            public readonly string File;
            private readonly Regex _start, _line;
            private readonly string _text;

            public Guard(string file, string start, string text)
            {
                File = file;
                _start = new Regex(start, RegexOptions.Multiline);
                _text = text;
                _line = new Regex(@"^[ \t]*" + Regex.Escape(text) + @"[ \t]*\r?\n", RegexOptions.Multiline);
            }

            /// <summary>The code with the line. Null if the method is not there exactly once.</summary>
            public string Add(string code)
            {
                if (_line.IsMatch(code)) return code;
                if (_start.Matches(code).Count != 1) return null;
                return _start.Replace(code, m => m.Value + m.Groups[1].Value + "    " + _text + m.Groups[2].Value);
            }

            public string Remove(string code)
            {
                return _line.Replace(code, "");
            }
        }

        [MenuItem("JetWars/Install New Explosions")]
        private static void Install()
        {
            if (!Ready()) return;
            string text = File.ReadAllText(Director), changed = Add(text);
            if (changed == null)
            {
                Tell("ExplosionDirector.cs sieht bei dir anders aus als erwartet. Ich habe nichts geändert.\nBitte schick Claude diese Datei:\n" + Director);
                return;
            }

            ExplosionTestScene.Problems.Clear();
            Directory.CreateDirectory(ExplosionTestScene.Root + "Generated");
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            GameObject go = new GameObject(GameExplosions.Prefab);
            SimulatedBlast blast = ExplosionTestScene.Fill(go.AddComponent<SimulatedBlast>());
            SerializedObject so = new SerializedObject(blast);
            so.FindProperty("ownLight").boolValue = false; // light and burn marks come from the ExplosionDirector
            so.ApplyModifiedPropertiesWithoutUndo();
            go.AddComponent<GameExplosions>();
            PrefabUtility.SaveAsPrefabAsset(go, Folder + "/" + GameExplosions.Prefab + ".prefab");
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            if (ExplosionTestScene.Problems.Count > 0)
            {
                Tell("Bitte Foto davon schicken. Im Spiel ist noch nichts geändert.\n" + string.Join("\n", ExplosionTestScene.Problems));
                return;
            }

            OpenFlightScene();
            if (changed != text) File.WriteAllText(Director, changed);
            string missing = Protect();
            Tell("Die neuen Explosionen sind im Spiel." + missing + "\nWarte, bis Unity fertig geladen hat, dann drück Play.");
            AssetDatabase.Refresh();
        }

        [MenuItem("JetWars/Remove New Explosions")]
        private static void Uninstall()
        {
            if (!Ready()) return;
            string text = File.ReadAllText(Director), changed = Remove(text);
            AssetDatabase.DeleteAsset(Folder + "/" + GameExplosions.Prefab + ".prefab");
            if (changed != text) File.WriteAllText(Director, changed);
            foreach (Guard guard in Guards)
            {
                if (!File.Exists(guard.File)) continue;
                string code = File.ReadAllText(guard.File), without = guard.Remove(code);
                if (without != code) File.WriteAllText(guard.File, without);
            }
            Tell("Die alten Explosionen sind wieder da.");
            AssetDatabase.Refresh();
        }

        /// <summary>Adds the guards. Returns a sentence about files that look different and were left alone.</summary>
        private static string Protect()
        {
            string missing = "";
            foreach (Guard guard in Guards)
            {
                string code = File.Exists(guard.File) ? File.ReadAllText(guard.File) : "", with = guard.Add(code);
                if (with == null) missing += "\n" + guard.File;
                else if (with != code) File.WriteAllText(guard.File, with);
            }
            return missing == "" ? "" : "\nDer Schutz vor roten Fehlern fehlt noch. Bitte schick Claude diese Dateien:" + missing + "\n";
        }

        private static bool Ready()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) Tell("Bitte zuerst Play beenden.");
            else if (!File.Exists(Director)) Tell("Diese Datei fehlt:\n" + Director);
            else return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            return false;
        }

        private static void OpenFlightScene()
        {
            if (!File.Exists(FlightScene)) return;
            EditorSceneManager.OpenScene(FlightScene);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(FlightScene);
        }

        private static void Tell(string message)
        {
            Debug.Log("[JetWars] " + message);
            EditorUtility.DisplayDialog(Title, message, "OK");
        }

        /// <summary>The code with the new lines. Null if the places for them are not there exactly once.</summary>
        internal static string Add(string code)
        {
            if (Asked.IsMatch(code)) return code;
            if (Start.Matches(code).Count != 1 || Fire.Matches(code).Count != 1) return null;
            code = Start.Replace(code, m => m.Value + string.Format(Ask, m.Groups[1].Value, m.Groups[2].Value));
            return Fire.Replace(code, "$1if (rest == null) $2");
        }

        internal static string Remove(string code)
        {
            return Asked.Replace(code, "").Replace("if (rest == null) _fx.Fireballs(p,", "_fx.Fireballs(p,");
        }
    }
}
