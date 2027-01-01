using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>One simulation stored as volumes: smoke, heat, light and motion in space instead of a flat picture.</summary>
    [Serializable]
    public sealed class VolumeSheet
    {
        public string name;
        [Tooltip("Packed numbers, see werkzeug/voxel.py.")]
        public TextAsset data;
        public Material material;
        [Min(2)] public int frames;
        public int columns, rows;
        [Tooltip("Voxels of one picture.")]
        public Vector3Int fine, coarse;
        [Min(0.1f)] public float seconds;
        [Min(1f)] public float crowding;
        public bool loop;
        [Tooltip("Smoke density per metre at full value, fastest motion (metres per second).")]
        public float thick, speed;
        [Tooltip("Where the blast sits in the box: 0 = at the bottom, 0.5 = in the middle (in the air).")]
        [Range(0f, 0.5f)] public float middle;
        [Tooltip("Half width and height of the box in every picture (metres).")]
        public float[] half, top;

        /// <summary>Bytes of all volumes once unpacked.</summary>
        public int Size => Cells(fine) * 2 + Cells(coarse) * 4 * 3;

        private int Cells(Vector3Int one)
        {
            return one.x * columns * one.y * rows * one.z;
        }

        /// <summary>Unpacks the numbers. Touches nothing of Unity, so it may run on another thread.</summary>
        public static byte[] Unpack(byte[] packed, int size)
        {
            byte[] raw = new byte[size];
            using (GZipStream stream = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress))
            {
                int at = 0;
                while (at < size)
                {
                    int got = stream.Read(raw, at, size - at);
                    if (got <= 0) throw new InvalidDataException("Volume data is too short: " + at + " of " + size + " bytes");
                    at += got;
                }
            }
            return raw;
        }

        /// <summary>Time at which a picture was taken.</summary>
        public float TimeOf(float frame)
        {
            return loop ? seconds * frame / frames : seconds * Mathf.Pow(Mathf.Max(0f, frame + 0.6f) / frames, crowding);
        }

        /// <summary>This picture, the next one, how far between them, seconds between them.</summary>
        public Vector4 At(float time)
        {
            if (loop)
            {
                float at = Mathf.Repeat(time / seconds, 1f) * frames;
                int first = Mathf.Min((int)at, frames - 1);
                return new Vector4(first, (first + 1) % frames, at - first, seconds / frames);
            }
            float place = frames * Mathf.Pow(Mathf.Clamp01(time / seconds), 1f / crowding) - 0.6f;
            int frame = Mathf.Clamp(Mathf.FloorToInt(place), 0, frames - 2);
            float from = TimeOf(frame), to = TimeOf(frame + 1);
            return new Vector4(frame, frame + 1, Mathf.Clamp01((time - from) / (to - from)), to - from);
        }
    }
}
