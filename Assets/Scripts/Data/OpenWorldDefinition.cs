using UnityEngine;

namespace VelocityRush.Data
{
    /// <summary>
    /// Data for one repo-supplied city. The editor bootstrap creates these assets after importing
    /// the GLB files; gameplay only consumes the resulting prefab and route data.
    /// </summary>
    [CreateAssetMenu(fileName = "OpenWorld_", menuName = "Velocity Rush/Open World City")]
    public class OpenWorldDefinition : ScriptableObject
    {
        [Tooltip("Stable session/save key, for example manhattan, los-angeles or miami.")]
        public string id = "manhattan";
        public string displayName = "Manhattan";
        [Tooltip("Imported GLB saved as a prefab. It is not a primitive placeholder.")]
        public GameObject cityModel;

        [Header("Gameplay layout")]
        public Vector3 spawnPosition = new Vector3(0f, 1f, -108f);
        public Vector3 spawnEuler = new Vector3(0f, 90f, 0f);
        [Min(60f)] public float worldSize = 360f;
        [Min(4f)] public float roadWidth = 14f;
        public bool addCityColliders = true;

        [Tooltip("Optional authored mission positions. Empty uses the generated city route.")]
        public Vector3[] missionPositions = new Vector3[0];
        [Tooltip("Optional closed race route. Empty uses a rectangular route around the city.")]
        public Vector3[] raceWaypoints = new Vector3[0];
        [Min(1)] public int raceLaps = 1;
        [Min(2)] public int missionCheckpointCount = 5;
    }
}
