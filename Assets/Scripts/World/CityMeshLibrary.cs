using UnityEngine;

namespace JetWars.World
{
    /// <summary>
    /// Container asset for the generated city meshes. Stored in binary, because the project's
    /// text serialization would make thousands of buildings several times larger on disk.
    /// </summary>
    [PreferBinarySerialization]
    public sealed class CityMeshLibrary : ScriptableObject
    {
    }
}
