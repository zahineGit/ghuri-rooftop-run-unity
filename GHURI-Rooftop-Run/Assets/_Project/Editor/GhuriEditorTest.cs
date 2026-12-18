using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ghuri.EditorTools
{
    /// <summary>
    /// Test tool: play the game in the Editor without anyone at the keyboard.
    /// Launch the Editor with
    ///   -executeMethod Ghuri.EditorTools.GhuriEditorTest.Run -ghedtest &lt;folder&gt; -ghcapture &lt;folder&gt; [-ghparkour]
    /// It opens the Main scene, enters Play mode (the game's capture autopilot starts a run and takes screenshots),
    /// counts every warning, error and exception, leaves Play mode after 40 s and writes report.txt to the folder.
    /// </summary>
    [InitializeOnLoad]
    public static class GhuriEditorTest
    {
        const string KeyDir = "ghedtest.dir", KeyStart = "ghedtest.start", KeyBg = "ghedtest.bg";
        const float PlaySeconds = 40f;

        static GhuriEditorTest()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(KeyDir, ""))) return;
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        public static void Run()
        {
            string dir = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ghedtest") dir = args[i + 1];
            if (dir == null) { Debug.LogError("[GHURI] editor test: no -ghedtest folder"); return; }
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "report.txt"), $"[test] started {System.DateTime.Now:HH:mm:ss}\n");
            SessionState.SetString(KeyDir, dir);
            SessionState.SetFloat(KeyStart, -1f);
            // the game must keep running while the Editor window is in the background
            SessionState.SetBool(KeyBg, PlayerSettings.runInBackground);
            PlayerSettings.runInBackground = true;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.isPlaying = true;
        }

        static void Write(string line)
        {
            string dir = SessionState.GetString(KeyDir, "");
            if (dir.Length == 0) return;
            try { File.AppendAllText(Path.Combine(dir, "report.txt"), line + "\n"); } catch { }
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Log)
            {
                if (msg.StartsWith("[GHURI]")) Write("[log] " + msg);
                return;
            }
            string first = stack.Split('\n')[0];
            Write($"[{type}] {msg} | {first}");
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            Write($"[test] play mode: {s} at {System.DateTime.Now:HH:mm:ss}");
            if (s == PlayModeStateChange.EnteredPlayMode) SessionState.SetFloat(KeyStart, (float)EditorApplication.timeSinceStartup);
            if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetFloat(KeyStart, -1f) > 0f) Finish();
        }

        static void Tick()
        {
            float start = SessionState.GetFloat(KeyStart, -1f);
            if (!EditorApplication.isPlaying || start <= 0f) return;
            if (EditorApplication.timeSinceStartup - start > PlaySeconds)
            {
                Write($"[test] frames={Time.frameCount} realtime={Time.realtimeSinceStartup:0.0}s");
                EditorApplication.isPlaying = false;
            }
        }

        static void Finish()
        {
            PlayerSettings.runInBackground = SessionState.GetBool(KeyBg, false);
            Write($"[test] done {System.DateTime.Now:HH:mm:ss}");
            SessionState.EraseString(KeyDir);
            SessionState.EraseFloat(KeyStart);
            Application.logMessageReceived -= OnLog;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
        }
    }
}
