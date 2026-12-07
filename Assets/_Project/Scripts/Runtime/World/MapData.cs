using System;
using UnityEngine;

namespace TSim.Runtime.World
{
    // harita.json dosyasinin C# karsiligi. JsonUtility bu siniflari doldurur.
    // Kural geregi alanlar private + [SerializeField]; disariya sadece okuma acik.

    [Serializable]
    public sealed class MapNode
    {
        [SerializeField] private int id;
        [SerializeField] private string name;
        [SerializeField] private string type;     // sehir, liman, istasyon, maden, doner, depo, makas
        [SerializeField] private float x;
        [SerializeField] private float z;

        public int Id => id;
        public string Name => name;
        public string Type => type;
        public float X => x;
        public float Z => z;
    }

    [Serializable]
    public sealed class MapEdge
    {
        [SerializeField] private int id;
        [SerializeField] private int a;
        [SerializeField] private int b;
        [SerializeField] private string kind;     // ana, dal, cevre, eski
        [SerializeField] private float km;
        [SerializeField] private float speed;
        [SerializeField] private bool elec;
        [SerializeField] private bool mountain;
        [SerializeField] private float[] pts;     // x0,z0,x1,z1,... (metre)
        [SerializeField] private float[] viaducts;

        public int Id => id;
        public int A => a;
        public int B => b;
        public string Kind => kind;
        public float Km => km;
        public float Speed => speed;
        public bool Electric => elec;
        public bool Mountain => mountain;
        public float[] Points => pts;
        public float[] Viaducts => viaducts;
    }

    [Serializable]
    public sealed class MapPolyline
    {
        [SerializeField] private float[] pts;
        public float[] Points => pts;
    }

    [Serializable]
    public sealed class MapLake
    {
        [SerializeField] private float x;
        [SerializeField] private float z;
        [SerializeField] private float rx;
        [SerializeField] private float rz;
        public float X => x;
        public float Z => z;
        public float RadiusX => rx;
        public float RadiusZ => rz;
    }

    [Serializable]
    public sealed class MapData
    {
        [SerializeField] private MapNode[] nodes;
        [SerializeField] private MapEdge[] edges;
        [SerializeField] private MapPolyline[] rivers;
        [SerializeField] private float[] coast;          // kiyi cizgisi, kuzeyden guneye
        [SerializeField] private MapLake[] lakes;
        [SerializeField] private float[] peaks;          // x, z, yukseklik, ...
        [SerializeField] private float[] mountainPoly;

        public MapNode[] Nodes => nodes;
        public MapEdge[] Edges => edges;
        public MapPolyline[] Rivers => rivers;
        public float[] Coast => coast;
        public MapLake[] Lakes => lakes;
        public float[] Peaks => peaks;
        public float[] MountainPolygon => mountainPoly;

        public static MapData FromJson(string json) => JsonUtility.FromJson<MapData>(json);
    }
}
