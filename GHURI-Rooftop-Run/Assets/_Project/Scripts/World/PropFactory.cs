using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Wraps an imported Tripo model so it is ready for the track: one material, base centred on the pivot,
    /// scaled to a target height in metres, plus a soft contact shadow. Used only while pools prewarm,
    /// so a run makes no Instantiate calls.
    /// </summary>
    public static class PropFactory
    {
        public static Transform Make(string name, GameObject model, Material mat, float height, Transform parent,
                                     Mesh blob, Material blobMat, float shadowSize, float maxFootprint = 0f)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            if (model == null) return root;

            var inst = Object.Instantiate(model, root, false);
            inst.name = "Model";
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            var b = new Bounds();
            bool any = false;
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = true;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.allowOcclusionWhenDynamic = false;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any || b.size.y < 1e-4f) return root;

            float s = height / b.size.y;
            if (maxFootprint > 0f) s = Mathf.Min(s, maxFootprint / Mathf.Max(b.size.x, b.size.z));
            // bounds are in world space with root at the parent's origin; move the base centre to the pivot
            var local = root.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            inst.transform.localScale *= s;
            inst.transform.localPosition = -local * s;

            if (blob != null && blobMat != null && shadowSize > 0f)
            {
                var sh = PoolFactory.MeshObject("Shadow", blob, blobMat, root);
                sh.localPosition = new Vector3(0, 0.02f, 0);
                float fx = Mathf.Max(b.size.x, 0.3f) * s * shadowSize, fz = Mathf.Max(b.size.z, 0.3f) * s * shadowSize;
                sh.localScale = new Vector3(fx, 1f, fz);
            }
            return root;
        }
    }
}
