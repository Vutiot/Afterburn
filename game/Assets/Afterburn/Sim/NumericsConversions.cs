namespace Afterburn.Sim
{
    /// <summary>The only place where Rules vectors and Unity vectors meet.</summary>
    public static class NumericsConversions
    {
        public static System.Numerics.Vector3 ToNumerics(this UnityEngine.Vector3 v) =>
            new System.Numerics.Vector3(v.x, v.y, v.z);

        public static UnityEngine.Vector3 ToUnity(this System.Numerics.Vector3 v) =>
            new UnityEngine.Vector3(v.X, v.Y, v.Z);

        public static System.Numerics.Quaternion ToNumerics(this UnityEngine.Quaternion q) =>
            new System.Numerics.Quaternion(q.x, q.y, q.z, q.w);
    }
}
