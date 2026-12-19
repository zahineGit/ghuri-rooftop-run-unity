using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Ghuri.EditorTools
{
    /// <summary>
    /// Art import step of GHURI > Setup Project. Applies mobile-friendly import settings to the generated art
    /// (Gemini concepts, modelled in Tripo, rigged in Mixamo), builds the kid's Animator controller and the
    /// textured materials, and wires it all into GameAssets.
    /// </summary>
    public static class GhuriArt
    {
        const string Art = "Assets/_Project/Art";
        const string Mats = "Assets/_Project/Materials";
        const string ControllerPath = "Assets/_Project/Config/Kid.controller";

        // clip file, Animator state name, looping, and whether root height gets baked into the pose
        static readonly (string file, string state, bool loop, bool bakeY)[] Clips =
        {
            ("idle", "Idle", true, true),
            ("run", "Run", true, true),
            ("jump", "Jump", false, false),
            ("fall", "Fall", true, false),
            ("slide", "Slide", false, true),
            ("stumble", "Stumble", false, true),
            ("crash", "Crash", false, true),
            ("land-roll", "Roll", false, true),
            ("vault", "Vault", false, false),
            ("climb", "Climb", false, false),
            ("wallrun", "WallRun", true, true),
        };

        public static void Import(GameAssets a)
        {
            // ---- textures
            Tex($"{Art}/Kid/kid_basecolor.png", 1024, true);
            foreach (var p in new[] { "tank", "dish", "drums", "plant", "stair", "crates", "bench", "buckets", "antenna" })
                if (System.IO.File.Exists($"{Art}/Props/prop-{p}_basecolor.jpg")) Tex($"{Art}/Props/prop-{p}_basecolor.jpg", 512, true);
            Tex($"{Art}/Textures/roof_concrete.jpg", 1024, true);
            Tex($"{Art}/Textures/plaster.png", 1024, true);
            Tex($"{Art}/Textures/facade.png", 1024, true);
            Tex($"{Art}/Textures/fabric.png", 512, true);
            foreach (var n in Skylines) if (System.IO.File.Exists($"{Art}/Textures/{n}.jpg")) Tex($"{Art}/Textures/{n}.jpg", 2048, false);
            foreach (var n in TileSets) { Tex($"{Art}/Textures/{n}_tile.png", 1024, true); Nrm($"{Art}/Textures/{n}_nrm.png"); }
            Nrm($"{Art}/Textures/facade_nrm.png");
            Tex($"{Art}/Textures/graffiti_ghuri.png", 512, false, true);
            Tex($"{Art}/Textures/grime_atlas.png", 1024, false, true);

            // ---- the kid: build a humanoid avatar from the Mixamo rig and retarget every clip onto it
            string kidPath = $"{Art}/Kid/ghuri-kid.fbx";
            if (System.IO.File.Exists(kidPath)) ImportKid(a, kidPath);
            else
            {
                // the Mixamo files are not in the public repo; everything else still sets up
                Debug.LogWarning("[GHURI] no rigged kid in Art/Kid, so the kid is skipped. See docs/MIXAMO_SETUP.md");
                a.kidModel = null;
                a.kidController = null;
            }
            a.kidMaterial = Lit("Kid", $"{Art}/Kid/kid_basecolor.png", m => m.SetFloat("_Rim", 0.55f));

            // ---- props
            GameObject Prop(string n) { if (!System.IO.File.Exists($"{Art}/Props/prop-{n}.fbx")) { Debug.LogWarning("[GHURI] missing prop " + n); return null; } Model($"{Art}/Props/prop-{n}.fbx").SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}/Props/prop-{n}.fbx"); }
            Material PropMat(string n) => Lit("Prop_" + n, $"{Art}/Props/prop-{n}_basecolor.jpg", m => m.SetFloat("_Rim", 0.3f));
            a.tankModel = Prop("tank"); a.tankMat = PropMat("tank");
            // the generated tank texture is a flat toy-like blue; age it into sun-faded, dusty plastic
            a.tankMat.SetFloat("_Sat", 0.58f);
            a.tankMat.SetColor("_Tint", new Color(0.86f, 0.86f, 0.9f));
            a.tankMat.SetFloat("_Macro", 0.4f);
            a.tankMat.SetFloat("_Spec", 0.08f);
            a.dishModel = Prop("dish"); a.dishMat = PropMat("dish");
            a.drumsModel = Prop("drums"); a.drumsMat = PropMat("drums");
            a.plantModel = Prop("plant"); a.plantMat = PropMat("plant");
            a.stairModel = Prop("stair"); a.stairMat = PropMat("stair");
            a.crateModel = Prop("crates"); a.crateMat = a.crateModel ? PropMat("crates") : null;
            a.benchModel = Prop("bench"); a.benchMat = a.benchModel ? PropMat("bench") : null;
            a.bucketModel = Prop("buckets"); a.bucketMat = a.bucketModel ? PropMat("buckets") : null;
            a.antennaModel = Prop("antenna"); a.antennaMat = a.antennaModel ? PropMat("antenna") : null;

            // ---- rooftop kit surfaces, each with its own normal map, sheen and macro variation
            a.floorMats = new[]
            {
                Surface("Floor_Concrete", "roof_concrete", 1.0f, 0.22f, 14f, 0.7f, m => m.SetColor("_Tint", new Color(1.04f, 0.98f, 0.94f))),
                Surface("Floor_Terrazzo", "floor_terrazzo", 0.35f, 0.4f, 30f, 0.65f, m => m.SetColor("_Tint", new Color(1.0f, 0.97f, 0.93f))),
                Surface("Floor_Terracotta", "floor_terracotta", 1.1f, 0.3f, 18f, 0.6f, m => m.SetColor("_Tint", new Color(0.98f, 0.92f, 0.88f))),
            };
            a.wallMats = new[]
            {
                Surface("Wall_Cream", "wall_concrete", 1.0f, 0.12f, 10f, 0f, null),
                Surface("Wall_Rose", "wall_concrete", 1.0f, 0.12f, 10f, 0f, m => { m.SetFloat("_HueShift", 0f); m.SetFloat("_Sat", 1f); m.SetColor("_Tint", new Color(1.04f, 0.86f, 0.84f)); }),
                Surface("Wall_Mint", "wall_concrete", 1.0f, 0.12f, 10f, 0f, m => { m.SetFloat("_HueShift", 0f); m.SetFloat("_Sat", 0.8f); m.SetColor("_Tint", new Color(0.84f, 0.96f, 0.92f)); }),
            };
            a.brickMat = Surface("Brick", "wall_brick", 1.2f, 0.18f, 12f, 0.35f, null);
            a.capMat = Surface("Cap", "plaster", 0.8f, 0.2f, 12f, 0f, m => { m.SetColor("_Tint", new Color(0.94f, 0.9f, 0.84f)); m.SetFloat("_Sat", 0.6f); });
            a.metalMat = Surface("Metal", "plaster", 0.5f, 0.9f, 48f, 0f, m => { m.SetColor("_Tint", new Color(0.2f, 0.42f, 0.38f)); m.SetFloat("_Sat", 0.2f); m.SetFloat("_Rim", 0.5f); });
            a.decalMat = Mat("Decal_Ghuri", "GHURI/Decal", $"{Art}/Textures/graffiti_ghuri.png", null);
            a.grimeMat = Mat("Grime", "GHURI/Decal", $"{Art}/Textures/grime_atlas.png", m => m.SetFloat("_Fade", 1f));
            a.roofMat = a.floorMats[0];
            a.plasterMat = a.capMat;
            a.woodMat = Lit("Wood", $"{Art}/Textures/plaster.png", m => { m.SetColor("_Tint", new Color(0.66f, 0.45f, 0.3f)); m.SetFloat("_Sat", 1.25f); m.SetFloat("_Rim", 0.2f); });
            a.fabricMat = Lit("Fabric", $"{Art}/Textures/fabric.png", m => { m.SetFloat("_Cull", 0f); m.SetFloat("_Sway", 1f); m.SetFloat("_Rim", 0.6f); });
            a.facadeMats = new[]
            {
                Lit("Facade_Pink", $"{Art}/Textures/facade.png", FacadeRelief),
                Lit("Facade_Mint", $"{Art}/Textures/facade.png", m => { FacadeRelief(m); m.SetFloat("_HueShift", 0.42f); m.SetFloat("_Sat", 0.8f); }),
                Lit("Facade_Cream", $"{Art}/Textures/facade.png", m => { FacadeRelief(m); m.SetFloat("_HueShift", 0.08f); m.SetFloat("_Sat", 0.45f); m.SetColor("_Tint", new Color(1.08f, 1.03f, 0.92f)); }),
                Lit("Facade_Blue", $"{Art}/Textures/facade.png", m => { FacadeRelief(m); m.SetFloat("_HueShift", -0.38f); m.SetFloat("_Sat", 0.75f); }),
                Lit("Facade_Ochre", $"{Art}/Textures/facade.png", m => { FacadeRelief(m); m.SetFloat("_HueShift", 0.12f); m.SetFloat("_Sat", 1.1f); }),
            };
            a.backdropMat = Mat("Backdrop", "GHURI/Backdrop", $"{Art}/Textures/skyline_backdrop.jpg", null);
            a.backdrops = Skylines.Select(n => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{n}.jpg")).Where(t => t != null).ToArray();
            foreach (var m in a.facadeMats) EditorUtility.SetDirty(m);
            EditorUtility.SetDirty(a);
        }

        static readonly string[] Skylines = { "skyline_backdrop", "skyline_oldtown", "skyline_market" };   // by district

        /// <summary>
        /// Hooks any missing district skylines into GameAssets after a recompile, so new paintings show up
        /// without rerunning Setup Project. A no-op once everything is linked.
        /// </summary>
        [InitializeOnLoadMethod]
        static void LinkSkylinesOnLoad()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var a = AssetDatabase.LoadAssetAtPath<GameAssets>("Assets/_Project/Config/GameAssets.asset");
                if (a == null) return;
                int files = Skylines.Count(n => System.IO.File.Exists($"{Art}/Textures/{n}.jpg"));
                if (a.backdrops != null && a.backdrops.Length >= files && a.backdrops.All(t => t != null)) return;
                AssetDatabase.Refresh();
                foreach (var n in Skylines) if (System.IO.File.Exists($"{Art}/Textures/{n}.jpg")) Tex($"{Art}/Textures/{n}.jpg", 2048, false);
                a.backdrops = Skylines.Select(n => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Textures/{n}.jpg")).Where(t => t != null).ToArray();
                EditorUtility.SetDirty(a);
                AssetDatabase.SaveAssets();
                Debug.Log($"[GHURI] linked {a.backdrops.Length} district skylines");
            };
        }
        static readonly string[] TileSets = { "roof_concrete", "floor_terrazzo", "floor_terracotta", "wall_brick", "wall_concrete", "plaster" };

        static void FacadeRelief(Material m)
        {
            Relief(m, $"{Art}/Textures/facade_nrm.png", 0.9f, 0.12f, 12f, 0f);
        }

        /// <summary>Kit surface material from a tiling albedo and its generated normal map, with sheen and macro variation.</summary>
        static Material Surface(string name, string set, float bump, float spec, float gloss, float macro, System.Action<Material> init)
            => Lit(name, $"{Art}/Textures/{set}_tile.png", m =>
            {
                Relief(m, $"{Art}/Textures/{set}_nrm.png", bump, spec, gloss, macro);
                m.SetFloat("_Rim", 0.2f);
                init?.Invoke(m);
            });

        static void Relief(Material m, string nrm, float bump, float spec, float gloss, float macro)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrm));
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_BumpScale", bump);
            m.SetFloat("_Spec", spec);
            m.SetFloat("_Gloss", gloss);
            m.SetFloat("_Macro", macro);
        }

        static void Nrm(string path)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) throw new System.Exception("[GHURI] missing normal map " + path);
            ti.textureType = TextureImporterType.NormalMap;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.filterMode = FilterMode.Bilinear;
            ti.anisoLevel = 2;
            // crunch keeps the web download small, which matters on phone connections
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = true;
            ti.compressionQuality = 60;
            ti.SaveAndReimport();
        }

        static void ImportKid(GameAssets a, string kidPath)
        {
            var mi = Model(kidPath);
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = false;
            mi.optimizeGameObjects = false;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(kidPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isHuman) Debug.LogError("[GHURI] kid avatar is not humanoid");

            foreach (var c in Clips)
            {
                string path = $"{Art}/Kid/kid@{c.file}.fbx";
                if (!System.IO.File.Exists(path)) continue;   // reported as a missing clip below
                var ai = Model(path);
                ai.animationType = ModelImporterAnimationType.Human;
                ai.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                ai.sourceAvatar = avatar;
                ai.importAnimation = true;
                ai.animationCompression = ModelImporterAnimationCompression.Optimal;
                var clips = ai.defaultClipAnimations;
                foreach (var ca in clips)
                {
                    ca.name = c.state;
                    ca.loopTime = c.loop;
                    ca.loopPose = c.loop;
                    ca.lockRootRotation = true;
                    ca.keepOriginalOrientation = true;
                    ca.lockRootHeightY = c.bakeY;
                    ca.keepOriginalPositionY = true;
                    ca.lockRootPositionXZ = false;   // the game moves the kid forward itself
                    ca.keepOriginalPositionXZ = true;
                }
                ai.clipAnimations = clips;
                ai.SaveAndReimport();
            }

            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var c in Clips)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath($"{Art}/Kid/kid@{c.file}.fbx").OfType<AnimationClip>()
                    .FirstOrDefault(x => !x.name.StartsWith("__preview__"));
                var st = sm.AddState(c.state);
                st.motion = clip;
                st.writeDefaultValues = true;
                if (c.state == "Idle") sm.defaultState = st;
                if (clip == null) Debug.LogError("[GHURI] missing clip " + c.file);
                else Debug.Log($"[GHURI] clip {c.state} length={clip.length:0.00}s");
                if (c.state == "WallRun")
                {
                    // mirrored copy for walls on the other side, saves a second clip
                    var m = sm.AddState("WallRunM");
                    m.motion = clip;
                    m.mirror = true;
                    m.writeDefaultValues = true;
                }
            }

            a.kidModel = AssetDatabase.LoadAssetAtPath<GameObject>(kidPath);
            a.kidController = ctrl;
        }

        static ModelImporter Model(string path)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(path);
            if (mi == null) throw new System.Exception("[GHURI] missing model " + path);
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importVisibility = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.isReadable = false;
            mi.importAnimation = false;
            return mi;
        }

        static void Tex(string path, int max, bool repeat, bool alpha = false)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) throw new System.Exception("[GHURI] missing texture " + path);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = alpha;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = max;
            ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.anisoLevel = repeat ? 2 : 1;
            // crunched DXT is several times smaller to download than plain DXT
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = true;
            ti.compressionQuality = 60;
            ti.SaveAndReimport();
        }

        static Material Lit(string name, string texPath, System.Action<Material> init) => Mat(name, "GHURI/Lit", texPath, init);

        static Material Mat(string name, string shader, string texPath, System.Action<Material> init)
        {
            string path = $"{Mats}/{name}.mat";
            var sh = Shader.Find(shader);
            if (sh == null) throw new System.Exception("[GHURI] Shader not found: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            init?.Invoke(m);
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
