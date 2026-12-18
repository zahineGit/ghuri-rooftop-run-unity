using UnityEngine;

namespace Ghuri
{
    /// <summary>Best score and settings, kept in PlayerPrefs. On WebGL that ends up in the browser's IndexedDB.</summary>
    public class SaveService
    {
        const string KBest = "ghuri.best", KMuted = "ghuri.muted", KQuality = "ghuri.quality.v2",
                     KTutorial = "ghuri.tutorial", KShake = "ghuri.shake", KGlideHint = "ghuri.glidehint";

        public int Best { get; private set; }
        public bool Muted { get; private set; }
        /// <summary>0 Low, 1 High, 2 Auto. Auto is the default; it starts at medium and adapts to the device.</summary>
        public int Quality { get; private set; }
        public bool TutorialDone { get; private set; }
        public bool ShakeOn { get; private set; }
        public bool GlideHintSeen { get; private set; }

        public SaveService()
        {
            Best = PlayerPrefs.GetInt(KBest, 0);
            Muted = PlayerPrefs.GetInt(KMuted, 0) == 1;
            Quality = Mathf.Clamp(PlayerPrefs.GetInt(KQuality, 2), 0, 2);
            TutorialDone = PlayerPrefs.GetInt(KTutorial, 0) == 1;
            ShakeOn = PlayerPrefs.GetInt(KShake, 1) == 1;
            GlideHintSeen = PlayerPrefs.GetInt(KGlideHint, 0) == 1;
        }

        /// <returns>True if the score beat the saved best.</returns>
        public bool SubmitScore(int score)
        {
            if (score <= Best) return false;
            Best = score;
            PlayerPrefs.SetInt(KBest, score);
            PlayerPrefs.Save();
            return true;
        }

        public void SetMuted(bool v) { Muted = v; PlayerPrefs.SetInt(KMuted, v ? 1 : 0); PlayerPrefs.Save(); }
        public void SetQuality(int q) { Quality = q; PlayerPrefs.SetInt(KQuality, q); PlayerPrefs.Save(); }
        public void SetShake(bool v) { ShakeOn = v; PlayerPrefs.SetInt(KShake, v ? 1 : 0); PlayerPrefs.Save(); }
        public void MarkTutorialDone() { if (TutorialDone) return; TutorialDone = true; PlayerPrefs.SetInt(KTutorial, 1); PlayerPrefs.Save(); }
        public void MarkGlideHintSeen() { if (GlideHintSeen) return; GlideHintSeen = true; PlayerPrefs.SetInt(KGlideHint, 1); PlayerPrefs.Save(); }
    }

    /// <summary>Score is metres run, plus a bonus per token and per near miss (values in RunnerConfig).</summary>
    public class ScoreService
    {
        readonly RunnerConfig _cfg;
        public float Distance;
        public int Tokens;
        public int NearMisses;

        public ScoreService(RunnerConfig cfg) { _cfg = cfg; }

        public void Reset() { Distance = 0; Tokens = 0; NearMisses = 0; }

        public int Score => Mathf.FloorToInt(Distance) + Tokens * _cfg.tokenValue + NearMisses * _cfg.nearMissBonus;
    }
}
