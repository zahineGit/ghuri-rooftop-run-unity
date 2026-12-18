using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ghuri.EditorTools
{
    /// <summary>
    /// For the duration of a Web build, points three URP shader references at a WebGL-safe no-op shader:
    /// CoreCopy (render-graph copy pass, needs native render passes), StencilDitherMaskSeed (stencil LOD
    /// cross-fade; the game has no LOD groups) and HDRDebugView (HDR output debugging). WebGL 2 supports none
    /// of the three originals, so the player would log "shader is not supported on this GPU" for each at start.
    /// URP still creates materials from the first two at start, so they cannot simply be removed (a null
    /// shader logs its own error); the no-op shader keeps URP happy and is never drawn with on WebGL.
    /// The original references are restored when the build ends, even if it fails.
    /// </summary>
    sealed class WebShaderSwap : IDisposable
    {
        // settings type (full name) -> shader property
        static readonly (string type, string prop)[] Refs =
        {
            ("UnityEngine.Rendering.RenderGraphModule.Util.RenderGraphUtilsResources", "coreCopyPS"),
            ("UnityEngine.Rendering.Universal.UniversalRendererResources", "stencilDitherMaskSeedPS"),
            ("UnityEngine.Rendering.Universal.UniversalRenderPipelineDebugShaders", "hdrDebugViewPS"),
        };

        readonly List<(object settings, System.Reflection.PropertyInfo prop, Shader original)> _swapped = new List<(object, System.Reflection.PropertyInfo, Shader)>();

        readonly List<(object holder, System.Reflection.FieldInfo field, Shader original)> _fields = new List<(object, System.Reflection.FieldInfo, Shader)>();

        public WebShaderSwap()
        {
            var noop = Shader.Find("Hidden/GHURI/WebNoop");
            if (noop == null) { Debug.LogWarning("[GHURI] WebNoop shader missing: URP shaders left as they are"); return; }

            // the renderer assets still carry an old, unused (obsolete) copy of the HDR debug shader reference,
            // which pulls HDRDebugView into the build on its own: swap it too (by reflection, it is obsolete API)
            foreach (var guid in AssetDatabase.FindAssets("t:ScriptableRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                var dsField = data?.GetType().GetField("debugShaders");
                var holder = dsField?.GetValue(data);
                var f = holder?.GetType().GetField("hdrDebugViewPS");
                if (f == null) continue;
                _fields.Add((holder, f, f.GetValue(holder) as Shader));
                f.SetValue(holder, noop);
                Debug.Log($"[GHURI] web build: {data.name}.debugShaders.hdrDebugViewPS -> WebNoop");
            }
            var get = typeof(GraphicsSettings).GetMethods().First(m => m.Name == "GetRenderPipelineSettings" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
            foreach (var (typeName, propName) in Refs)
            {
                var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName)).FirstOrDefault(x => x != null);
                if (t == null) { Debug.LogWarning("[GHURI] no settings type " + typeName); continue; }
                object s;
                try { s = get.MakeGenericMethod(t).Invoke(null, null); }
                catch (Exception e) { Debug.LogWarning($"[GHURI] {t.Name}: {e.InnerException?.Message ?? e.Message}"); continue; }
                var p = t.GetProperty(propName);
                if (s == null || p == null || !p.CanWrite) { Debug.LogWarning($"[GHURI] cannot swap {t.Name}.{propName}"); continue; }
                var original = p.GetValue(s) as Shader;
                p.SetValue(s, noop);
                _swapped.Add((s, p, original));
                Debug.Log($"[GHURI] web build: {t.Name}.{propName} -> WebNoop (was {(original ? original.name : "none")})");
            }
        }

        public void Dispose()
        {
            foreach (var (s, p, original) in _swapped) p.SetValue(s, original);
            _swapped.Clear();
            foreach (var (h, f, original) in _fields) f.SetValue(h, original);
            _fields.Clear();
        }
    }
}
