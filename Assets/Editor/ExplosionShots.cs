using System;
using JetWars.Combat;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace JetWars.EditorTools
{
    /// <summary>Pictures of every kind of explosion at fixed moments, taken outside Play mode.</summary>
    internal static class ExplosionShots
    {
        public delegate void Shoot(string name, Vector3 position, Vector3 lookAt, float fov);

        /// <summary>Open meadow next to the runway: no trees in front of the picture.</summary>
        internal static readonly Vector3 OpenGround = new Vector3(-220f, 900f, -1700f);

        /// <summary>The densest wood on a gentle slope.</summary>
        internal static readonly Vector3 Wood = new Vector3(1840f, 900f, -2300f);

        private const float Step = 1f / 60f;

        public static void Capture(Shoot shoot)
        {
            ExplosionDirector source = Object.FindAnyObjectByType<ExplosionDirector>();
            if (source == null) return;
            Random.State before = Random.state;
            Random.InitState(7); // the same picture every time, so versions can be compared

            Vector3 air = new Vector3(300f, 420f, -1900f), airEye = air + new Vector3(-60f, 15f, -190f);
            With(source, d => d.ExplodeInAir(ExplosionKind.DroneKill, air, new Vector3(60f, 0f, 20f)), new[] { 0.05f, 0.35f, 1.1f, 6f },
                i => shoot("20_kill_" + i, airEye, air + new Vector3(10f, 5f, 0f), 50f));
            With(source, d => d.ExplodeInAir(ExplosionKind.MissileAir, air, Vector3.zero), new[] { 0.3f },
                i => shoot("21_missile_air", airEye, air, 50f));

            if (Hit(OpenGround, Vector3.down, out RaycastHit ground))
            {
                Vector3 p = ground.point;
                Vector3 eye = ShotCamera.ClearView(p, new Vector3(-70f, 40f, -190f), 30f);
                With(source, d => d.ExplodeOnSurface(ground, false), new[] { 0.5f, 2f }, i => shoot("22_ground_" + i, eye, p + Vector3.up * 30f, 50f));
                With(source, d => d.ExplodeOnSurface(ground, true), new[] { 0.6f, 24f }, i =>
                {
                    shoot("23_crash_" + i, p + new Vector3(-90f, 60f, -260f), p + Vector3.up * 50f, 55f);
                    if (i == 1) shoot("24_column_3km", p + new Vector3(-900f, 350f, -2850f), p + Vector3.up * 100f, 60f);
                });
            }
            // What is left when fire and smoke are gone: a crash in a wood, seen from above.
            if (Hit(Wood, Vector3.down, out RaycastHit wood))
            {
                Vector3 p = wood.point;
                With(source, d => d.ExplodeOnSurface(wood, true), new[] { 0.5f, 2f, 20f, 170f }, i =>
                    shoot("27_wood_" + i, p + new Vector3(-90f, 130f, -230f), p + Vector3.up * 10f, 55f));
            }
            if (Hit(new Vector3(-900f, 60f, -250f), Vector3.left, out RaycastHit wall))
            {
                Vector3 p = wall.point;
                With(source, d => d.ExplodeOnSurface(wall, false), new[] { 0.5f, 3f, 20f, 130f }, i => shoot("25_building_" + i, p + new Vector3(170f, 45f, -110f), p, 50f));
            }

            // The atomic bomb on New York, from the distance of a jet that has turned away.
            if (Hit(new Vector3(-1900f, 900f, -300f), Vector3.down, out RaycastHit city))
            {
                Vector3 p = city.point, far = new Vector3(-700f, 420f, -2300f);
                With(source, d => d.Detonate(city), new[] { 0.15f, 1.5f, 5f, 14f, 60f }, i =>
                {
                    shoot("30_atomic_" + i, far, p + Vector3.up * 380f, 62f);
                    if (i == 4) shoot("31_atomic_ruins", p + new Vector3(250f, 420f, -950f), p, 60f);
                });
            }

            Vector3 start = new Vector3(-250f, 480f, -2000f);
            With(source, d => { }, new[] { 2.6f }, i => shoot("26_missile_trail", start + new Vector3(330f, 30f, -160f), start + new Vector3(330f, 20f, 500f), 64f), TrailOf(start));
            Random.state = before;
        }

        internal static bool Hit(Vector3 from, Vector3 direction, out RaycastHit hit)
        {
            return Physics.Raycast(from, direction, out hit, 4000f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>A missile on a wide curve across the picture.</summary>
        private static Action<ExplosionDirector, float> TrailOf(Vector3 start)
        {
            Vector3 position = start, direction = new Vector3(0.75f, 0.05f, 0.65f).normalized;
            float carry = 0f;
            return (director, time) =>
            {
                if (time > 2.3f) return;
                if (time < Step) director.MissileIgnition(position, direction, direction * 300f);
                direction = Quaternion.Euler(0f, -14f * Step, 0f) * direction;
                Vector3 next = position + direction * ((300f + 130f * time) * Step);
                director.MissileTrail(position, next, ref carry);
                position = next;
            };
        }

        internal static void With(ExplosionDirector source, Action<ExplosionDirector> start, float[] moments, Action<int> picture, Action<ExplosionDirector, float> every = null)
        {
            GameObject copy = Object.Instantiate(source.gameObject);
            copy.hideFlags = HideFlags.HideAndDontSave;
            ExplosionDirector director = copy.GetComponent<ExplosionDirector>();
            Mesh lumps = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                Physics.SyncTransforms();
                director.Setup();
                // Flying lumps as an ordinary object: it can be photographed any number of times.
                GameObject rubble = new GameObject("Rubble");
                rubble.transform.SetParent(copy.transform, false);
                rubble.AddComponent<MeshFilter>().sharedMesh = lumps;
                MeshRenderer shown = rubble.AddComponent<MeshRenderer>();
                start(director);
                float time = 0f;
                for (int i = 0; i < moments.Length; i++)
                {
                    for (; time < moments[i]; time += Step)
                    {
                        every?.Invoke(director, time);
                        director.StepWithParticles(Step);
                    }
                    shown.sharedMaterial = director.FreezeRubble(lumps);
                    picture(i);
                }
            }
            finally
            {
                director.Release();
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(lumps);
            }
        }
    }
}
