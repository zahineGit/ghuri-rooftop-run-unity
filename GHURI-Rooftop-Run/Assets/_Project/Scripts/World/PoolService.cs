using System.Collections.Generic;
using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Pools for every runtime object (chunks, obstacles, tokens, props). Everything is created up front,
    /// so a run makes zero Instantiate/Destroy calls.
    /// </summary>
    public class Pool
    {
        readonly Stack<Transform> _free;
        readonly System.Func<Transform> _factory;
        public readonly string Name;
        public int Created { get; private set; }

        public Pool(string name, int prewarm, System.Func<Transform> factory)
        {
            Name = name;
            _factory = factory;
            _free = new Stack<Transform>(prewarm * 2);
            for (int i = 0; i < prewarm; i++)
            {
                var t = Create();
                t.gameObject.SetActive(false);
                _free.Push(t);
            }
        }

        Transform Create()
        {
            Created++;
            return _factory();
        }

        public Transform Get()
        {
            var t = _free.Count > 0 ? _free.Pop() : Create();
            t.gameObject.SetActive(true);
            return t;
        }

        public void Release(Transform t)
        {
            t.gameObject.SetActive(false);
            _free.Push(t);
        }
    }

    public static class PoolFactory
    {
        public static Transform MeshObject(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.allowOcclusionWhenDynamic = false;
            return go.transform;
        }

        /// <summary>A mesh with one material per submesh (rooftop kit pieces).</summary>
        public static Transform MeshObject(string name, Mesh mesh, Material[] mats, Transform parent)
        {
            var t = MeshObject(name, mesh, mats[0], parent);
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            return t;
        }

        public static void SetMesh(Transform t, Mesh mesh)
        {
            t.GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
