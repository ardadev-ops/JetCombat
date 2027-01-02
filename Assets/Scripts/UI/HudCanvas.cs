using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.UI
{
    /// <summary>
    /// Collects the bars, lines and boxes of the HUD and draws them as one piece. Unity's GUI sends every
    /// rectangle to the graphics card by itself, about 150 per frame. Texts still go through the GUI, after the
    /// shapes they lie on. Without the shader it draws like before.
    /// </summary>
    public sealed class HudCanvas
    {
        private const int Layers = 2; // one mesh each, so the first is not overwritten while it waits to be drawn

        private struct Writing
        {
            public Rect Place;
            public string Text;
            public GUIStyle Style;
            public Color Color;
        }

        private readonly List<Vector3> _corners = new List<Vector3>(1024);
        private readonly List<Color> _colors = new List<Color>(1024);
        private readonly List<int> _triangles = new List<int>(1536);
        private readonly List<Writing> _writings = new List<Writing>(128);
        private readonly Mesh[] _meshes = new Mesh[Layers];
        private int _layer;
        private Material _material;
        private bool _gathers;

        /// <summary>False = every shape by itself, as before. For comparing.</summary>
        public static bool Merged { get; set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Merged = true;
        }

        /// <summary>Start of a picture.</summary>
        public void Begin()
        {
            if (_meshes[0] == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                for (int i = 0; i < Layers; i++)
                {
                    _meshes[i] = new Mesh { name = "Hud", hideFlags = HideFlags.HideAndDontSave };
                    _meshes[i].MarkDynamic();
                }
                if (shader != null)
                {
                    _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    _material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    _material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    _material.SetInt("_Cull", (int)CullMode.Off);
                    _material.SetInt("_ZWrite", 0);
                    _material.SetInt("_ZTest", (int)CompareFunction.Always);
                }
            }
            _layer = 0;
            _gathers = Merged && _material != null;
            Clear();
        }

        public void Dispose()
        {
            foreach (Mesh mesh in _meshes) if (mesh != null) Object.Destroy(mesh);
            if (_material != null) Object.Destroy(_material);
        }

        /// <summary>One colour. Follows GUI.matrix as it is now.</summary>
        public void Shape(Rect rect, Color color, Texture2D white)
        {
            if (!_gathers)
            {
                Color old = GUI.color;
                GUI.color = color;
                GUI.DrawTexture(rect, white, ScaleMode.StretchToFill);
                GUI.color = old;
                return;
            }
            if (color.a <= 0f) return;
            Matrix4x4 matrix = GUI.matrix;
            int first = _corners.Count;
            _corners.Add(matrix.MultiplyPoint3x4(new Vector3(rect.xMin, rect.yMin)));
            _corners.Add(matrix.MultiplyPoint3x4(new Vector3(rect.xMax, rect.yMin)));
            _corners.Add(matrix.MultiplyPoint3x4(new Vector3(rect.xMax, rect.yMax)));
            _corners.Add(matrix.MultiplyPoint3x4(new Vector3(rect.xMin, rect.yMax)));
            for (int i = 0; i < 4; i++) _colors.Add(color);
            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }

        /// <summary>Uses GUI.color as it is now. Texts always stand upright, so GUI.matrix is the one of the whole HUD.</summary>
        public void Text(Rect rect, string text, GUIStyle style)
        {
            if (!_gathers) GUI.Label(rect, text, style);
            else if (GUI.color.a > 0f && !string.IsNullOrEmpty(text)) _writings.Add(new Writing { Place = rect, Text = text, Style = style, Color = GUI.color });
        }

        /// <summary>Draws what has gathered: shapes first, texts on top. Everything after this lies above.</summary>
        public void Flush()
        {
            if (_corners.Count > 0)
            {
                Mesh mesh = _meshes[_layer];
                _layer = (_layer + 1) % Layers;
                mesh.Clear();
                mesh.SetVertices(_corners);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_triangles, 0, false);
                _material.SetPass(0);
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f); // like the GUI: pixels, y downwards
                Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
                GL.PopMatrix();
            }
            Color old = GUI.color;
            foreach (Writing writing in _writings)
            {
                GUI.color = writing.Color;
                GUI.Label(writing.Place, writing.Text, writing.Style);
            }
            GUI.color = old;
            Clear();
        }

        private void Clear()
        {
            _corners.Clear();
            _colors.Clear();
            _triangles.Clear();
            _writings.Clear();
        }
    }
}
