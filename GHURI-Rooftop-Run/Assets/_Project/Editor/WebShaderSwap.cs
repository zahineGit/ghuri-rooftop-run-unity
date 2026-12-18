using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ghuri.EditorTools
{
    /// <summary>
    /// Swaps three URP shader references for a no-op shader while a Web build runs, and puts them back
    /// on Dispose, whether the build worked or not.
    ///
    /// The three are CoreCopy (render-graph copy pass, needs native render passes), StencilDitherMaskSeed
    /// (stencil LOD cross-fade, and the game has no LOD groups) and HDRDebugView (HDR output debugging).
    /// None of them run on WebGL 2, so each one logs "shader is not supported on this GPU" at startup.
    /// Nulling them out isn't an option because URP still builds materials from the first two at start
    /// and a null shader logs its own error. The no-op compiles and is never actually drawn with.
    /// </summary>
    sealed class WebShaderSwap : IDisposable
    {
        // render pipeline settings type (full name, resolved by reflection) and its shader property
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

            // Renderer assets still hold an obsolete copy of the HDR debug shader reference, and that alone
            // drags HDRDebugView into the build. Swap it as well, via reflection since the API is obsolete.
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
