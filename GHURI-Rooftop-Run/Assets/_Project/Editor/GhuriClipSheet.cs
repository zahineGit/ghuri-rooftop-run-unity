using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghuri.EditorTools
{
    /// <summary>
    /// Debug tool that renders each of the kid's clips as a contact sheet of side-view poses, one PNG per
    /// clip. Handy for reading timings by eye, like when the hand plants on a vault or a climb tops out.
    /// Batch mode: -executeMethod Ghuri.EditorTools.GhuriClipSheet.Render -ghclipdir &lt;folder&gt;
    /// </summary>
    public static class GhuriClipSheet
    {
        public static void Render()
        {
            string dir = "ClipSheets";
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ghclipdir") dir = args[i + 1];
            Directory.CreateDirectory(dir);

            var assets = AssetDatabase.LoadAssetAtPath<GameAssets>("Assets/_Project/Config/GameAssets.asset");
            if (assets == null || assets.kidModel == null) { Debug.LogError("[GHURI] clipsheet: no GameAssets/kidModel"); return; }

            var kid = Object.Instantiate(assets.kidModel);
            foreach (var r in kid.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = assets.kidMaterial;
                r.sharedMaterials = mats;
            }
            var anim = kid.GetComponent<Animator>();
            if (anim == null) anim = kid.AddComponent<Animator>();
            anim.runtimeAnimatorController = assets.kidController;
            anim.applyRootMotion = false;
            float h = 0f;
            foreach (var r in kid.GetComponentsInChildren<SkinnedMeshRenderer>(true)) h = Mathf.Max(h, r.bounds.size.y);
            if (h > 0.01f) kid.transform.localScale *= 1.25f / h;

            var lightGo = new GameObject("L");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            lightGo.transform.rotation = Quaternion.Euler(35f, -60f, 0f);

            // ground line plus a 0.72 m wall as a height reference
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.localScale = new Vector3(0.2f, 0.02f, 4f);
            ground.transform.position = new Vector3(0, -0.01f, 0);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.localScale = new Vector3(0.2f, 0.72f, 0.06f);
            wall.transform.position = new Vector3(0.3f, 0.36f, 0.9f);

            var camGo = new GameObject("C");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.3f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.86f, 0.84f, 0.8f);
            camGo.transform.position = new Vector3(6f, 0.9f, 0.6f);
            camGo.transform.LookAt(new Vector3(0f, 0.9f, 0.6f));

            const int W = 220, H = 260;
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var read = new Texture2D(W, H, TextureFormat.RGB24, false);

            string[] states = { "Run", "Jump", "Fall", "Slide", "Roll", "Vault", "Climb", "WallRun", "Stumble", "WallRun@back", "WallRunM@back" };
            foreach (var entry in states)
            {
                // "@back" entries are shot from behind like the game camera, with a wall on the clip's side
                bool back = entry.EndsWith("@back");
                string st = back ? entry.Substring(0, entry.Length - 5) : entry;
                if (back)
                {
                    camGo.transform.position = new Vector3(0f, 0.9f, -6f);
                    camGo.transform.rotation = Quaternion.identity;
                    wall.transform.localScale = new Vector3(0.06f, 2.4f, 2f);
                    wall.transform.position = new Vector3(st == "WallRun" ? -0.75f : 0.75f, 1.2f, 0.5f);
                }
                else
                {
                    camGo.transform.position = new Vector3(6f, 0.9f, 0.6f);
                    camGo.transform.LookAt(new Vector3(0f, 0.9f, 0.6f));
                    wall.transform.localScale = new Vector3(0.2f, 0.72f, 0.06f);
                    wall.transform.position = new Vector3(0.3f, 0.36f, 0.9f);
                }
                var clip = FindClip(assets.kidController, st == "WallRunM" ? "WallRun" : st);
                if (clip == null) { Debug.LogWarning("[GHURI] clipsheet: no clip " + st); continue; }
                float step = clip.length > 1.6f ? 0.1f : 0.05f;
                int n = Mathf.Min(48, Mathf.CeilToInt(clip.length / step) + 1);
                int cols = 12, rows = Mathf.CeilToInt(n / (float)cols);
                var sheet = new Texture2D(W * cols, H * rows, TextureFormat.RGB24, false);
                var fill = new Color32[sheet.width * sheet.height];
                for (int i = 0; i < fill.Length; i++) fill[i] = new Color32(40, 40, 40, 255);
                sheet.SetPixels32(fill);
                for (int i = 0; i < n; i++)
                {
                    float t = Mathf.Min(clip.length, i * step);
                    anim.Rebind();
                    anim.Play(st, 0, t / clip.length);
                    anim.Update(0f);
                    kid.transform.position = Vector3.zero;
                    cam.Render();
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    read.Apply();
                    RenderTexture.active = null;
                    int cx = (i % cols) * W, cy = (rows - 1 - i / cols) * H;
                    sheet.SetPixels(cx, cy, W, H, read.GetPixels());
                    Label(sheet, cx + 4, cy + H - 14, Mathf.RoundToInt(t * 100f));
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(dir, $"clip-{entry.Replace("@", "-")}.png"), sheet.EncodeToPNG());
                Debug.Log($"[GHURI] clipsheet {st} length={clip.length:0.00}s frames={n} step={step}");
            }
        }

        static AnimationClip FindClip(RuntimeAnimatorController c, string state)
        {
            var ac = c as UnityEditor.Animations.AnimatorController;
            if (ac == null) return null;
            foreach (var s in ac.layers[0].stateMachine.states)
                if (s.state.name == state) return s.state.motion as AnimationClip;
            return null;
        }

        // 3x5 pixel digits, drawn at 2x, to stamp each frame with its time in hundredths of a second
        static readonly string[] Digits = { "111101101101111", "010110010010111", "111001111100111", "111001111001111", "101101111001001", "111100111001111", "111100111101111", "111001001001001", "111101111101111", "111101111001111" };
        static void Label(Texture2D tex, int x, int y, int value)
        {
            string s = value.ToString();
            for (int k = 0; k < s.Length; k++)
            {
                string g = Digits[s[k] - '0'];
                for (int r = 0; r < 5; r++)
                    for (int c = 0; c < 3; c++)
                        if (g[r * 3 + c] == '1')
                            for (int py = 0; py < 2; py++)
                                for (int px = 0; px < 2; px++)
                                    tex.SetPixel(x + k * 8 + c * 2 + px, y + (4 - r) * 2 + py, Color.black);
            }
        }
    }
}
