using System.Collections.Generic;
using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// A simple Transform pool used for everything the track spawns (roofs, obstacles, tokens, props).
    /// Pools prewarm at boot so a normal run never instantiates or destroys anything.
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
        /// <summary>A bare mesh renderer with shadows, probes and occlusion culling all off, to keep it cheap.</summary>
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

        /// <summary>Multi-material version for kit pieces. Unlike the single-material one, these cast and receive shadows.</summary>
        public static Transform MeshObject(string name, Mesh mesh, Material[] mats, Transform parent)
        {
            var t = MeshObject(name, mesh, mats[0], parent);
            var r = t.GetComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            return t;
        }
    }
}
