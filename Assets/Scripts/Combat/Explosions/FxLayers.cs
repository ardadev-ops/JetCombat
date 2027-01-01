using System;
using System.Collections.Generic;
using JetWars.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetWars.Combat
{
    /// <summary>Kinds of particles an explosion is made of, in drawing order from back to front.</summary>
    public enum FxLayer
    {
        Shock,
        Trail,
        Column,
        Ring,
        Smoke,
        Cloud,
        Dust,
        Debris,
        Flames,
        FireA,
        FireB,
        Sparks,
        Drops,
        Brands,
        Flash,
    }

    /// <summary>Materials of the layers, filled by the scene builder.</summary>
    [Serializable]
    public struct FxMaterials
    {
        public Material shock, billow, smoke, flames, fireA, fireB, spark, flash, debris, smokeLine;
    }

    /// <summary>How the particles of one layer move and change. Everything else comes with each particle.</summary>
    public struct FxLayerSpec
    {
        /// <summary>Slows the dust ring down (m/s per second); its speed is chosen to match.</summary>
        public const float RingDrag = 260f;

        public int Max;
        public float Gravity;
        /// <summary>Unity takes this off the speed every second, whatever the speed is (m/s per second).</summary>
        public float Drag;
        /// <summary>Speed the particle drifts at by the end of its life (wind and rising heat, m/s).</summary>
        public Vector3 Drift;
        public AnimationCurve Size, Alpha;
        public int Tiles;
        /// <summary>How often the flipbook runs through during the life of a particle.</summary>
        public float Cycles;

        private static AnimationCurve Curve(params float[] timeAndValue)
        {
            Keyframe[] keys = new Keyframe[timeAndValue.Length / 2];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(timeAndValue[i * 2], timeAndValue[i * 2 + 1]);
            return new AnimationCurve(keys);
        }

        public static FxLayerSpec For(FxLayer layer)
        {
            FxLayerSpec s = new FxLayerSpec { Max = 400, Tiles = 1, Size = Curve(0f, 1f, 1f, 1f), Alpha = Curve(0f, 1f, 1f, 0f) };
            switch (layer)
            {
                case FxLayer.Shock:
                    s.Max = 40; s.Size = Curve(0f, 0.1f, 0.4f, 0.64f, 1f, 1f);
                    break;
                case FxLayer.Trail: // grows from a jet to a solid white rope, then drifts apart
                    s.Max = 5200; s.Drift = new Vector3(5f, 0.8f, 2f); s.Tiles = 8; s.Cycles = 0.5f;
                    s.Size = Curve(0f, 0.22f, 0.04f, 0.55f, 0.4f, 0.85f, 1f, 1.4f); s.Alpha = Curve(0f, 1f, 0.55f, 0.95f, 0.85f, 0.45f, 1f, 0f);
                    break;
                case FxLayer.Column:
                    s.Max = 1900; s.Drag = 0.3f; s.Drift = new Vector3(10f, 19f, 4.2f); s.Tiles = 8; s.Cycles = 0.8f;
                    s.Size = Curve(0f, 0.22f, 0.25f, 0.55f, 1f, 1.5f); s.Alpha = Curve(0f, 0f, 0.03f, 1f, 0.6f, 0.9f, 1f, 0f);
                    break;
                case FxLayer.Ring: // dust racing outwards along the ground
                    s.Max = 420; s.Drag = RingDrag; s.Drift = new Vector3(4f, 1.5f, 1.6f); s.Tiles = 8; s.Cycles = 0.4f;
                    s.Size = Curve(0f, 0.25f, 0.25f, 0.8f, 1f, 1.5f); s.Alpha = Curve(0f, 0.9f, 0.3f, 0.75f, 1f, 0f);
                    break;
                case FxLayer.Smoke:
                case FxLayer.Cloud: // the same smoke without embers inside
                    s.Max = layer == FxLayer.Smoke ? 2200 : 900; s.Drift = new Vector3(8f, 4f, 3.4f); s.Tiles = 8; s.Cycles = 0.8f;
                    s.Size = Curve(0f, 0.3f, 0.06f, 0.75f, 0.3f, 1.2f, 1f, 2f); s.Alpha = Curve(0f, 0f, 0.025f, 1f, 0.55f, 0.9f, 1f, 0f);
                    break;
                case FxLayer.Dust: // shoots up, stops, sinks back
                    s.Max = 420; s.Gravity = 0.55f; s.Drag = 32f; s.Drift = new Vector3(3f, 0f, 1.2f); s.Tiles = 8; s.Cycles = 0.4f;
                    s.Size = Curve(0f, 0.25f, 0.12f, 0.7f, 1f, 1.7f); s.Alpha = Curve(0f, 1f, 0.35f, 0.9f, 1f, 0f);
                    break;
                case FxLayer.Debris:
                    s.Max = 320; s.Gravity = 1.6f; s.Alpha = Curve(0f, 1f, 1f, 1f);
                    break;
                case FxLayer.Flames:
                    s.Max = 480; s.Drift = new Vector3(2f, 5f, 0.8f); s.Tiles = 8; s.Cycles = 1f;
                    s.Size = Curve(0f, 0.5f, 0.3f, 1f, 1f, 0.55f); s.Alpha = Curve(0f, 0f, 0.15f, 1f, 0.6f, 0.9f, 1f, 0f);
                    break;
                case FxLayer.FireA:
                case FxLayer.FireB: // the flipbook itself turns from fire to black smoke
                    s.Max = 220; s.Drag = 2.2f; s.Drift = new Vector3(2f, 7f, 0.8f); s.Tiles = 5; s.Cycles = 1f;
                    s.Size = Curve(0f, 0.75f, 0.1f, 1.15f, 1f, 1.5f); s.Alpha = Curve(0f, 1f, 0.8f, 1f, 1f, 0f);
                    break;
                case FxLayer.Sparks:
                    s.Max = 1800; s.Gravity = 0.6f; s.Drag = 1.1f; s.Size = Curve(0f, 1f, 1f, 0.3f); s.Alpha = Curve(0f, 1f, 0.6f, 0.8f, 1f, 0f);
                    break;
                case FxLayer.Drops: // burning pieces: fall slowly enough to be seen as rain
                    s.Max = 1100; s.Gravity = 1.1f; s.Drag = 0.35f; s.Size = Curve(0f, 1f, 1f, 0.45f); s.Alpha = Curve(0f, 1f, 0.75f, 0.9f, 1f, 0f);
                    break;
                case FxLayer.Brands: // the fire on a piece of debris: flies exactly like it
                    s.Max = 320; s.Gravity = 1.6f; s.Size = Curve(0f, 1f, 1f, 0.35f); s.Alpha = Curve(0f, 1f, 0.7f, 0.85f, 1f, 0f);
                    break;
                case FxLayer.Flash:
                    s.Max = 60; s.Size = Curve(0f, 0.6f, 0.3f, 1f, 1f, 0.85f); s.Alpha = Curve(0f, 1f, 0.35f, 0.9f, 1f, 0f);
                    break;
            }
            return s;
        }
    }

    /// <summary>Creates one particle system per layer. All particles are emitted by hand, so nothing runs when nothing burns.</summary>
    public sealed class FxLayers
    {
        private static readonly List<ParticleSystemVertexStream> PuffStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2,
            ParticleSystemVertexStream.AnimBlend, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.Center, ParticleSystemVertexStream.SizeX,
        };

        private readonly ParticleSystem[] _systems;
        private readonly Mesh _shard;
        private readonly ParticleSystem.Particle[] _moved = new ParticleSystem.Particle[2600];
        private float _pending;
        private bool _odd;

        public FxLayers(Transform parent, in FxMaterials materials)
        {
            _shard = CreateShard();
            _systems = new ParticleSystem[Enum.GetValues(typeof(FxLayer)).Length];
            for (int i = 0; i < _systems.Length; i++) _systems[i] = Create(parent, (FxLayer)i, materials);
        }

        public int ParticleCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _systems.Length; i++) count += _systems[i].particleCount;
                return count;
            }
        }

        public int Count(FxLayer layer) => _systems[(int)layer].particleCount;

        public void Dispose()
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(_shard);
            else UnityEngine.Object.DestroyImmediate(_shard);
        }

        /// <summary>Moves everything on by hand, for pictures outside Play mode.</summary>
        public void Simulate(float dt)
        {
            for (int i = 0; i < _systems.Length; i++) _systems[i].Simulate(dt, false, false, false);
        }

        /// <summary>Lets the air carry smoke and flames along. Smoke and column take turns, one per frame.</summary>
        public void Stir(SmokeSwirl air, float dt)
        {
            // Each layer waits one frame, so it moves by the time of two.
            float both = dt + _pending;
            _pending = dt;
            _odd = !_odd;
            Stir(_odd ? FxLayer.Smoke : FxLayer.Column, air, both);
            Stir(FxLayer.Flames, air, dt);
        }

        private void Stir(FxLayer layer, SmokeSwirl air, float dt)
        {
            ParticleSystem system = _systems[(int)layer];
            if (system.particleCount == 0 || dt <= 0f) return;
            int count = system.GetParticles(_moved);
            for (int i = 0; i < count; i++) _moved[i].position += air.At(_moved[i].position) * dt;
            system.SetParticles(_moved, count);
        }

        public void Emit(FxLayer layer, Vector3 position, Vector3 velocity, float size, float lifetime, Color color)
        {
            if (!BlastPainter.Allows(position, velocity, size, lifetime)) return;
            ParticleSystem.EmitParams particle = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime,
                startColor = color,
            };
            if (layer == FxLayer.Debris)
            {
                particle.rotation3D = new Vector3(UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(0f, 360f), 0f);
                particle.angularVelocity3D = UnityEngine.Random.insideUnitSphere * 540f;
            }
            else if (layer != FxLayer.Sparks)
            {
                particle.rotation = UnityEngine.Random.Range(0f, 360f);
            }
            _systems[(int)layer].Emit(particle, 1);
        }

        private ParticleSystem Create(Transform parent, FxLayer layer, in FxMaterials materials)
        {
            FxLayerSpec spec = FxLayerSpec.For(layer);
            GameObject go = new GameObject("Fx" + layer);
            go.transform.SetParent(parent, false);
            // Fire and smoke show in the water, small parts and the bent air do not.
            if (layer is FxLayer.Shock or FxLayer.Debris or FxLayer.Sparks or FxLayer.Drops or FxLayer.Brands or FxLayer.Ring) go.layer = WaterMirror.UnmirroredLayer;
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = spec.Max;
            main.startSpeed = 0f;
            main.gravityModifier = spec.Gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            if (spec.Drag > 0f)
            {
                ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.limit = 100000f;
                limit.dampen = 0f;
                limit.drag = spec.Drag;
                limit.multiplyDragByParticleSize = false;
                limit.multiplyDragByParticleVelocity = false;
            }
            if (spec.Drift != Vector3.zero)
            {
                // Hot smoke rises at once; the wind takes hold of it bit by bit.
                ParticleSystem.VelocityOverLifetimeModule drift = system.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(spec.Drift.x, AnimationCurve.Linear(0f, 0.1f, 1f, 1f));
                drift.y = new ParticleSystem.MinMaxCurve(spec.Drift.y, AnimationCurve.Linear(0f, 1f, 1f, 0.35f));
                drift.z = new ParticleSystem.MinMaxCurve(spec.Drift.z, AnimationCurve.Linear(0f, 0.1f, 1f, 1f));
            }

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, spec.Size);
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(ToGradient(spec.Alpha));

            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            // The shaders dissolve particles close to the lens, so large ones may be drawn as large.
            renderer.maxParticleSize = 4f;
            renderer.sortingOrder = (int)layer;
            renderer.sharedMaterial = MaterialOf(layer, materials);

            if (spec.Tiles > 1)
            {
                ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = spec.Tiles;
                sheet.numTilesY = spec.Tiles;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, Mathf.Min(0.9999f, spec.Cycles)));
                // Billowing smoke and flames start anywhere; a fireball always starts with the blast.
                if (spec.Tiles == 8) sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
                renderer.SetActiveVertexStreams(PuffStreams);
                renderer.sortMode = ParticleSystemSortMode.Distance;
            }
            if (layer == FxLayer.Sparks)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.05f;
                renderer.lengthScale = 1.5f;
            }
            else if (layer == FxLayer.Drops)
            {
                AddLines(system, renderer, 0.55f, 0.8f, new Color(1f, 0.45f, 0.12f, 0.8f), materials.spark);
            }
            else if (layer == FxLayer.Brands)
            {
                AddLines(system, renderer, 0.5f, 0.3f, new Color(1f, 0.42f, 0.1f, 0.7f), materials.spark);
            }
            else if (layer == FxLayer.Debris)
            {
                main.startRotation3D = true;
                renderer.renderMode = ParticleSystemRenderMode.Mesh;
                renderer.alignment = ParticleSystemRenderSpace.World;
                renderer.mesh = _shard;
                AddLines(system, renderer, 0.9f, 1.5f, new Color(0.14f, 0.125f, 0.11f, 0.75f), materials.smokeLine);
            }
            system.Play();
            return system;
        }

        private static Material MaterialOf(FxLayer layer, in FxMaterials m)
        {
            switch (layer)
            {
                case FxLayer.Shock: return m.shock;
                case FxLayer.Flames: return m.flames;
                case FxLayer.FireA: return m.fireA;
                case FxLayer.FireB: return m.fireB;
                case FxLayer.Debris: return m.debris;
                case FxLayer.Sparks:
                case FxLayer.Drops:
                case FxLayer.Brands: return m.spark;
                case FxLayer.Smoke: return m.smoke;
                case FxLayer.Flash: return m.flash;
                default: return m.billow;
            }
        }

        private static void AddLines(ParticleSystem system, ParticleSystemRenderer renderer, float seconds, float endWidth, Color color, Material material)
        {
            ParticleSystem.TrailModule trails = system.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.lifetime = seconds / 3f; // share of the particle's life, which is about three seconds
            trails.minVertexDistance = 1.5f;
            trails.dieWithParticles = false;
            trails.inheritParticleColor = false;
            trails.sizeAffectsWidth = true;
            trails.sizeAffectsLifetime = false;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, endWidth));
            trails.colorOverLifetime = color;
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(ToGradient(AnimationCurve.Linear(0f, 1f, 1f, 0f)));
            renderer.trailMaterial = material;
        }

        private static Gradient ToGradient(AnimationCurve alpha)
        {
            Keyframe[] keys = alpha.keys;
            GradientAlphaKey[] alphas = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) alphas[i] = new GradientAlphaKey(keys[i].value, keys[i].time);
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphas);
            return gradient;
        }

        /// <summary>A bent piece of sheet metal.</summary>
        private static Mesh CreateShard()
        {
            Mesh mesh = new Mesh { name = "Shard" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.35f), new Vector3(0.45f, 0.1f, -0.5f), new Vector3(0.1f, 0.22f, 0.15f), new Vector3(-0.3f, -0.05f, 0.5f), new Vector3(0.1f, -0.12f, 0f),
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
