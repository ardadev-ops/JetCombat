using System.Collections.Generic;
using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// Houses brought down by an atomic bomb. The city shaders press them into heaps of rubble
    /// (JwCollapse in Damage.hlsl); here their colliders go, so nothing hits walls that are gone.
    /// </summary>
    public sealed class Collapse
    {
        private const int Count = 8;
        /// <summary>Within this share of the radius the houses are so low that they no longer stop anything.</summary>
        private const float Gone = 0.75f;
        private static readonly int PlacesId = Shader.PropertyToID("_JwCollapses"), TimesId = Shader.PropertyToID("_JwCollapseTimes");

        private readonly Vector4[] _places = new Vector4[Count], _times = new Vector4[Count];
        private readonly List<Collider> _off = new List<Collider>();
        private int _next;

        public Collapse()
        {
            Publish();
        }

        public void Level(Vector3 ground, float radius, float time)
        {
            // Houses must not stand up again: with all places taken the nearest one grows instead.
            int slot = _next < Count ? _next++ : Nearest(ground);
            bool taken = _places[slot].w > 0f;
            if (!taken) _times[slot].x = time;
            if (taken) ground = _places[slot];
            _places[slot] = new Vector4(ground.x, ground.y, ground.z, Mathf.Max(radius, _places[slot].w * (taken ? 1.15f : 1f)));
            Publish();

            float reach = _places[slot].w * Gone;
            foreach (Collider near in Physics.OverlapSphere(ground, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                Bounds box = near.bounds;
                Vector2 off = new Vector2(box.center.x - ground.x, box.center.z - ground.z);
                if (!(near is BoxCollider) || near.attachedRigidbody != null || box.size.y < 3f || off.magnitude > reach) continue;
                if (near.GetComponentInParent<PracticeTarget>() != null) continue;
                near.enabled = false;
                _off.Add(near);
            }
        }

        /// <summary>The houses stand again. Shader values outlive Play mode, so this has to happen.</summary>
        public void Release()
        {
            foreach (Collider collider in _off) if (collider != null) collider.enabled = true;
            _off.Clear();
            System.Array.Clear(_places, 0, Count);
            _next = 0;
            Publish();
        }

        private int Nearest(Vector3 ground)
        {
            int best = 0;
            for (int i = 1; i < Count; i++) if (((Vector3)_places[i] - ground).sqrMagnitude < ((Vector3)_places[best] - ground).sqrMagnitude) best = i;
            return best;
        }

        private void Publish()
        {
            Shader.SetGlobalVectorArray(PlacesId, _places);
            Shader.SetGlobalVectorArray(TimesId, _times);
        }
    }
}
