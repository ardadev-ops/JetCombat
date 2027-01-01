using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace JetWars.EditorTools
{
    /// <summary>Order in the folder of the design pictures: puts old ones away and writes down how bright the new ones are.</summary>
    internal static class ShotFiles
    {
        private const string Report = "helligkeit.txt";

        /// <summary>Moves the pictures of the last run into a folder named after the time they were taken.</summary>
        public static void Archive(string folder)
        {
            DateTime taken = DateTime.MinValue;
            string[] files = Array.FindAll(Directory.GetFiles(folder), file => file.EndsWith(".png") || Path.GetFileName(file) == Report);
            if (files.Length == 0) return;
            foreach (string file in files)
            {
                DateTime written = File.GetLastWriteTime(file);
                if (written > taken) taken = written;
            }
            string old = Path.Combine(folder, taken.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(old);
            foreach (string file in files)
            {
                string place = Path.Combine(old, Path.GetFileName(file));
                if (!File.Exists(place)) File.Move(file, place);
            }
        }

        public static void Begin(string folder)
        {
            File.WriteAllText(Path.Combine(folder, Report), "Helligkeit 0 bis 255: So dunkel oder dunkler sind 1, 10, 50 und 90 % der Pixel.\nBild;1 %;10 %;50 %;90 %\n");
        }

        /// <summary>Adds one picture to the report, and the city for the view of New York.</summary>
        public static void Measure(string folder, string name, Texture2D image)
        {
            string path = Path.Combine(folder, Report);
            Color32[] pixels = image.GetPixels32();
            File.AppendAllText(path, Line(name, pixels, image.width, image.height, 0, image.width, 0, image.height));
            if (name == "8_newyork") File.AppendAllText(path, Line(name + " Stadt", pixels, image.width, image.height, 450, 1400, 430, 640));
        }

        /// <summary>"top" and "bottom" are counted from the upper edge; the pixels start at the lower one.</summary>
        private static string Line(string name, Color32[] pixels, int width, int height, int left, int right, int top, int bottom)
        {
            int[] counts = new int[256];
            for (int y = top; y < bottom; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = left; x < right; x++)
                {
                    Color32 p = pixels[row + x];
                    counts[Mathf.Clamp(Mathf.RoundToInt(0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b), 0, 255)]++;
                }
            }
            int total = (right - left) * (bottom - top);
            return name + ";" + Level(counts, total, 0.01f) + ";" + Level(counts, total, 0.1f) + ";" + Level(counts, total, 0.5f) + ";" + Level(counts, total, 0.9f) + "\n";
        }

        private static int Level(int[] counts, int total, float share)
        {
            long wanted = (long)Math.Ceiling(total * (double)share), seen = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                seen += counts[i];
                if (seen >= wanted) return i;
            }
            return 255;
        }
    }
}
