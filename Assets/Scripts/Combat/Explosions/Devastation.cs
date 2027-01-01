using UnityEngine;

namespace JetWars.Combat
{
    /// <summary>
    /// What stays after a blast: hands the damage map to the shaders of ground, houses and trees
    /// (Damage.hlsl) and opens craters, throws up lumps and scatters clods, rubble and trunks around the impact.
    /// </summary>
    public sealed class Devastation
    {
        /// <summary>Half the width of the playable world (metres).</summary>
        private const float WorldHalf = 4500f;
        private static readonly int PlacesId = Shader.PropertyToID("_JwDamagePlaces"), HitsId = Shader.PropertyToID("_JwDamageHits"),
            GridId = Shader.PropertyToID("_JwDamageGrid"), WorldId = Shader.PropertyToID("_JwDamageWorld"), ClockId = Shader.PropertyToID("_JwDamageClock");

        private readonly DamageMap _map = new DamageMap(WorldHalf);
        private readonly CraterDebris _debris;
        private readonly Craters _craters;
        private readonly RubbleFlight _rubble;
        private readonly Collapse _collapse = new Collapse();
        private readonly Texture2D _grid;
        private float _clock;

        public int Count => _map.Count;
        public Craters Craters => _craters;
        public RubbleFlight Rubble => _rubble;

        public Devastation(Transform parent, Material rubble)
        {
            _craters = new Craters(parent);
            _debris = new CraterDebris(parent, rubble, _craters);
            _rubble = new RubbleFlight(rubble, _craters);
            _grid = new Texture2D(DamageMap.Cells * DamageMap.PerCell / 4, DamageMap.Cells, TextureFormat.RGBA32, false, true)
            {
                name = "DamageGrid", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            Publish();
        }

        public void OnSurface(Vector3 position, Vector3 normal, float radius, bool wall)
        {
            if (radius <= 0f) return;
            int entry = _map.Add(position, radius, 1f, _clock);
            Publish();
            if (!wall) _craters.Dig(position, radius, entry);
            _debris.Scatter(position, normal, radius, wall);
            _rubble.Throw(position, normal, radius);
        }

        /// <summary>Brings down the houses around an atomic hit. Comes before <see cref="OnSurface"/>, which needs free ground.</summary>
        public void Level(Vector3 ground, float radius)
        {
            _collapse.Level(ground, radius, _clock);
        }

        /// <summary>A blast in the air only matters to what stands close below it.</summary>
        public void InAir(Vector3 position, float radius)
        {
            if (radius <= 0f || !Physics.Raycast(position, Vector3.down, radius, ~0, QueryTriggerInteraction.Ignore)) return;
            _map.Add(position, radius, 1f, _clock);
            Publish();
        }

        public void Step(float dt)
        {
            _clock += dt;
            _craters.Step();
            _rubble.Step(dt);
            Shader.SetGlobalFloat(ClockId, _clock);
        }

        /// <summary>The world is whole again. Shader values outlive Play mode, so this has to happen.</summary>
        public void Release()
        {
            _map.Clear();
            _collapse.Release();
            Shader.SetGlobalVector(WorldId, Vector4.zero);
            _rubble.Dispose();
            _debris.Dispose();
            _craters.Dispose();
            if (Application.isPlaying) Object.Destroy(_grid);
            else Object.DestroyImmediate(_grid);
        }

        private void Publish()
        {
            _grid.LoadRawTextureData(_map.Grid);
            _grid.Apply(false);
            Shader.SetGlobalTexture(GridId, _grid);
            Shader.SetGlobalVectorArray(PlacesId, _map.Places);
            Shader.SetGlobalVectorArray(HitsId, _map.Hits);
            Shader.SetGlobalVector(WorldId, new Vector4(WorldHalf, 1f / _map.CellSize, _map.Count > 0 ? DamageMap.Cells : 0f, 0f));
            Shader.SetGlobalFloat(ClockId, _clock);
        }
    }
}
