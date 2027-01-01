// C# port of parts of ozz-animation (MIT, Copyright Guillaume Blanc, https://github.com/guillaumeblanc/ozz-animation):
// BlendingJob (src/animation/runtime/blending_job.cc) and FloatTrack sampling (track_sampling_job.cc).
// One joint at a time instead of four with SIMD; exact normalisation instead of the estimated one.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Ports.Ozz
{
    public struct JointPose
    {
        public Vector3 Translation, Scale;
        public Quaternion Rotation;

        public static readonly JointPose Identity = new JointPose { Scale = Vector3.one, Rotation = Quaternion.identity };
    }

    /// <summary>A pose and how much it counts. Additive layers may have a negative weight, which takes the pose away.</summary>
    public sealed class BlendLayer
    {
        public readonly JointPose[] Pose;
        public float Weight;

        public BlendLayer(int joints)
        {
            Pose = new JointPose[joints];
            for (int i = 0; i < joints; i++) Pose[i] = JointPose.Identity;
        }
    }

    public static class BlendingJob
    {
        /// <summary>Mixes the layers, fills up with the rest pose below "threshold", then adds the additive layers.</summary>
        public static void Run(JointPose[] rest, IReadOnlyList<BlendLayer> layers, IReadOnlyList<BlendLayer> additive, JointPose[] output, float threshold = 0.1f)
        {
            int passes = 0;
            float accumulated = 0f;
            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i].Weight <= 0f) continue;
                accumulated += layers[i].Weight;
                Blend(layers[i].Pose, layers[i].Weight, output, passes++ == 0);
            }
            float missing = threshold - accumulated;
            if (missing > 0f)
            {
                if (passes == 0)
                {
                    accumulated = 1f;
                    Array.Copy(rest, output, rest.Length);
                }
                else
                {
                    accumulated = threshold;
                    Blend(rest, missing, output, false);
                }
            }
            for (int i = 0; i < output.Length; i++)
            {
                output[i].Rotation = output[i].Rotation.normalized;
                output[i].Translation /= accumulated;
                output[i].Scale /= accumulated;
            }
            for (int i = 0; i < additive.Count; i++) if (additive[i].Weight != 0f) Add(additive[i], output);
        }

        private static void Blend(JointPose[] pose, float weight, JointPose[] output, bool first)
        {
            for (int i = 0; i < output.Length; i++)
            {
                Quaternion q = pose[i].Rotation;
                if (first)
                {
                    output[i].Translation = pose[i].Translation * weight;
                    output[i].Rotation = new Quaternion(q.x * weight, q.y * weight, q.z * weight, q.w * weight);
                    output[i].Scale = pose[i].Scale * weight;
                    continue;
                }
                Quaternion sum = output[i].Rotation;
                float side = Quaternion.Dot(sum, q) < 0f ? -weight : weight; // the shorter way round
                output[i].Translation += pose[i].Translation * weight;
                output[i].Rotation = new Quaternion(sum.x + q.x * side, sum.y + q.y * side, sum.z + q.z * side, sum.w + q.w * side);
                output[i].Scale += pose[i].Scale * weight;
            }
        }

        private static void Add(BlendLayer layer, JointPose[] output)
        {
            bool subtract = layer.Weight < 0f;
            float weight = Mathf.Abs(layer.Weight);
            for (int i = 0; i < output.Length; i++)
            {
                JointPose pose = layer.Pose[i];
                Quaternion q = pose.Rotation;
                float side = q.w < 0f ? -weight : weight;
                Quaternion part = new Quaternion(q.x * side, q.y * side, q.z * side, (Mathf.Abs(q.w) - 1f) * weight + 1f).normalized;
                Vector3 scale = pose.Scale * weight + Vector3.one * (1f - weight);
                if (subtract)
                {
                    output[i].Translation -= pose.Translation * weight;
                    output[i].Rotation *= new Quaternion(-part.x, -part.y, -part.z, part.w);
                    output[i].Scale = new Vector3(output[i].Scale.x / scale.x, output[i].Scale.y / scale.y, output[i].Scale.z / scale.z);
                }
                else
                {
                    output[i].Translation += pose.Translation * weight;
                    output[i].Rotation *= part;
                    output[i].Scale = Vector3.Scale(output[i].Scale, scale);
                }
            }
        }
    }

    /// <summary>A curve over 0..1 made of straight lines between keys.</summary>
    public sealed class FloatTrack
    {
        private readonly float[] _ratios, _values;

        public FloatTrack(float[] ratios, float[] values)
        {
            _ratios = ratios;
            _values = values;
        }

        public float Sample(float ratio)
        {
            ratio = Mathf.Clamp01(ratio);
            int next = 0;
            while (next < _ratios.Length && _ratios[next] <= ratio) next++;
            if (next == 0) return _values[0];
            if (next == _ratios.Length) return _values[next - 1];
            return Mathf.Lerp(_values[next - 1], _values[next], (ratio - _ratios[next - 1]) / (_ratios[next] - _ratios[next - 1]));
        }
    }
}
