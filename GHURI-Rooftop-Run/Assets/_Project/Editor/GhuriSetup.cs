using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ghuri.EditorTools
{
    /// <summary>
    /// Sets the project up from code and makes the builds, so a fresh clone needs one menu click.
    ///   GHURI > Setup Project             materials, config assets, the Main scene, render and player settings
    ///   GHURI > Build Web (release)       into ../builds/web
    ///   GHURI > Build Web (development)   into ../builds/web-dev, with the FPS counter
    ///   GHURI > Build Windows (test)      development exe into ../builds/windows
    /// From the command line:
    ///   Unity -batchmode -projectPath &lt;project folder&gt; -executeMethod Ghuri.EditorTools.GhuriSetup.SetupAndBuildWeb -quit
    /// </summary>
    public static class GhuriSetup
    {
        const string Root = "Assets/_Project";
        const string ScenePath = Root + "/Scenes/Main.unity";

        [MenuItem("GHURI/Setup Project", priority = 0)]
        public static void Setup()
        {
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Config");
            EnsureFolder(Root + "/Scenes");
            EnsureFolder(Root + "/Art");

            var world = Mat("World", "GHURI/World", m => { m.SetFloat("_Sway", 0); m.SetFloat("_Emissive", 0); });
            var sway = Mat("WorldSway", "GHURI/World", m => { m.SetFloat("_Sway", 1); m.SetFloat("_Emissive", 0); });
            var emissive = Mat("WorldEmissive", "GHURI/World", m => { m.SetFloat("_Sway", 0); m.SetFloat("_Emissive", 0.7f); m.SetFloat("_Glow", 0.45f); });
            var sky = Mat("Sky", "GHURI/Sky", null);
            var sil = Mat("Silhouette", "GHURI/Silhouette", null);
            var fxSoft = Mat("FxSoft", "GHURI/Fx", m => m.SetFloat("_Soft", 1));
            var fxSolid = Mat("FxSolid", "GHURI/Fx", m => m.SetFloat("_Soft", 0));
            // the Kite Wind ribbons and wisps blend additively (SrcAlpha One)
            var fxGlow = Mat("FxGlow", "GHURI/Fx", m => { m.SetFloat("_Soft", 1); m.SetFloat("_Add", 1); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); });
            var fxRibbon = Mat("FxRibbon", "GHURI/Fx", m => { m.SetFloat("_Soft", 0); m.SetFloat("_Ribbon", 1); m.SetFloat("_Add", 1); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One); });
            foreach (var m in new[] { world, sway, emissive, sky, sil, fxSoft, fxSolid, fxGlow, fxRibbon }) m.enableInstancing = false;

            var runner = LoadOrCreate<RunnerConfig>(Root + "/Config/RunnerConfig.asset");
            var diff = LoadOrCreate<DifficultyProfile>(Root + "/Config/DifficultyProfile.asset");
            var assets = LoadOrCreate<GameAssets>(Root + "/Config/GameAssets.asset");
            assets.runner = runner;
            assets.difficulty = diff;
            assets.world = world; assets.worldSway = sway; assets.worldEmissive = emissive;
            assets.sky = sky; assets.silhouette = sil; assets.fxSoft = fxSoft; assets.fxSolid = fxSolid; assets.fxGlow = fxGlow; assets.fxRibbon = fxRibbon;
            assets.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            const string logoPath = Root + "/Art/logo.png";
            if (File.Exists(logoPath))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(logoPath);
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.mipmapEnabled = false;
                    ti.alphaIsTransparency = true;
                    ti.maxTextureSize = 1024;
                    ti.textureCompression = TextureImporterCompression.Compressed;
                    ti.crunchedCompression = true;
                    ti.compressionQuality = 70;
                    ti.SaveAndReimport();
                }
                assets.logo = AssetDatabase.LoadAssetAtPath<Sprite>(logoPath);
            }
            GhuriArt.Import(assets);
            EditorUtility.SetDirty(assets);

            ConfigureRendering();
            ConfigurePlayer();
            BuildScene(assets);
            AssetDatabase.SaveAssets();
            Debug.Log("[GHURI] Setup complete.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Material Mat(string name, string shader, System.Action<Material> init)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var sh = Shader.Find(shader);
            if (sh == null) throw new System.Exception("[GHURI] Shader not found: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = sh;
            init?.Invoke(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void ConfigureRendering()
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (urp == null) throw new System.Exception("[GHURI] Assets/Settings/Mobile_RPAsset.asset is missing");

            // Mobile budget: one shadowed sun (1 cascade, 30 m), HDR for the bloom, no additional lights
            // and no depth or opaque texture copies. The Low quality tier turns shadows and post off.
            urp.renderScale = 1f;
            urp.msaaSampleCount = 2;
            urp.supportsHDR = true;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.shadowDistance = 30f;
            urp.shadowCascadeCount = 1;
            urp.shadowDepthBias = 1f;
            urp.shadowNormalBias = 1f;
            var so = new SerializedObject(urp);
            SetProp(so, "m_MainLightShadowsSupported", true);
            SetIntProp(so, "m_MainLightShadowmapResolution", 1024);
            SetProp(so, "m_AdditionalLightShadowsSupported", false);
            SetIntProp(so, "m_AdditionalLightsRenderingMode", 0); // disabled
            SetIntProp(so, "m_MainLightRenderingMode", 1);
            SetProp(so, "m_SoftShadowsSupported", true);
            SetProp(so, "m_UseSRPBatcher", true);
            SetProp(so, "m_SupportsDynamicBatching", false);
            SetProp(so, "m_SupportsTerrainHoles", false);
            SetIntProp(so, "m_ColorGradingMode", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            // no depth priming or depth copy on the renderer; nothing in the game reads scene depth
            var rdSo = new SerializedObject(AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/Mobile_Renderer.asset"));
            SetIntProp(rdSo, "m_DepthPrimingMode", 0);
            SetIntProp(rdSo, "m_CopyDepthMode", 0);
            rdSo.ApplyModifiedPropertiesWithoutUndo();

            GraphicsSettings.defaultRenderPipeline = urp;
            var names = QualitySettings.names;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
                QualitySettings.vSyncCount = 0;
                QualitySettings.antiAliasing = 0;
                QualitySettings.shadows = UnityEngine.ShadowQuality.All;
                QualitySettings.realtimeReflectionProbes = false;
                QualitySettings.skinWeights = SkinWeights.TwoBones;
            }
            QualitySettings.SetQualityLevel(current, false);
            EditorUtility.SetDirty(GraphicsSettings.GetGraphicsSettings());
        }

        static void SetProp(SerializedObject so, string name, bool v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.boolValue = v; else Debug.LogWarning("[GHURI] URP property not found: " + name);
        }

        static void SetIntProp(SerializedObject so, string name, int v)
        {
            var p = so.FindProperty(name);
            if (p != null) p.intValue = v; else Debug.LogWarning("[GHURI] URP property not found: " + name);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Zahine Abdullah";
            PlayerSettings.productName = "GHURI - Rooftop Run";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.runInBackground = false;
            PlayerSettings.stripUnusedMeshComponents = true;
            PlayerSettings.stripEngineCode = true;

            var web = NamedBuildTarget.WebGL;
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(web, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.SetApiCompatibilityLevel(web, ApiCompatibilityLevel.NET_Standard);
            // Gzip with the decompression fallback runs on any static host (itch.io, GitHub Pages) with no server config
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.initialMemorySize = 64;
            PlayerSettings.WebGL.maximumMemorySize = 1024;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.template = "PROJECT:GHURI";

            // for native builds: rotate freely, except upside-down portrait
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        static void BuildScene(GameAssets assets)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("GHURI");
            var boot = go.AddComponent<GameBootstrap>();
            boot.assets = assets;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;
            RenderSettings.fog = false;
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        // ------------------------------------------------------------------ builds

        [MenuItem("GHURI/Build Web (release)", priority = 20)]
        public static void BuildWebRelease() => BuildWeb(false);

        [MenuItem("GHURI/Build Web (development)", priority = 21)]
        public static void BuildWebDev() => BuildWeb(true);

        [MenuItem("GHURI/Build Windows (test)", priority = 22)]
        public static void BuildWindows()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.GetFullPath("../builds/windows/GHURI.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            };
            Report(BuildPipeline.BuildPlayer(opts));
        }

        // like the test build minus the development overlay, for clean screenshots
        public static void BuildWindowsRelease()
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.GetFullPath("../builds/windows-release/GHURI.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            Report(BuildPipeline.BuildPlayer(opts));
        }

        public static void SetupAndBuildWindowsRelease()
        {
            Setup();
            BuildWindowsRelease();
        }

        public static void BuildWeb(bool dev)
        {
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.GetFullPath(dev ? "../builds/web-dev" : "../builds/web"),
                target = BuildTarget.WebGL,
                options = dev ? BuildOptions.Development : BuildOptions.None,
            };
            // Three URP shaders can't run on WebGL 2 and would each log "not supported" in the browser.
            // Swap in a no-op for this build only; Dispose restores the originals.
            using (new WebShaderSwap())
                Report(BuildPipeline.BuildPlayer(opts));
        }

        static void Report(BuildReport r)
        {
            var s = r.summary;
            Debug.Log($"[GHURI] Build {s.result}: {s.outputPath}  size={s.totalSize / (1024f * 1024f):0.00} MB  time={s.totalTime}");
            if (Application.isBatchMode && s.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>Batch mode entry point: setup, then a release Web build.</summary>
        public static void SetupAndBuildWeb()
        {
            Setup();
            BuildWeb(false);
        }

        /// <summary>Batch mode entry point: setup, then the Windows test build used for screenshots and FPS checks.</summary>
        public static void SetupAndBuildWindows()
        {
            Setup();
            BuildWindows();
        }

        /// <summary>Batch mode entry point: setup only.</summary>
        public static void SetupOnly() => Setup();
    }
}
