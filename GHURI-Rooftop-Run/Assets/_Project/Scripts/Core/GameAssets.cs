using UnityEngine;

namespace Ghuri
{
    /// <summary>Every asset reference the game needs at runtime, in one place. GHURI > Setup Project (Editor/GhuriSetup.cs) creates and fills it.</summary>
    [CreateAssetMenu(menuName = "GHURI/Game Assets", fileName = "GameAssets")]
    public class GameAssets : ScriptableObject
    {
        public RunnerConfig runner;
        public DifficultyProfile difficulty;

        [Header("Materials")]
        public Material world;
        public Material worldSway;
        public Material worldEmissive;
        public Material sky;
        public Material silhouette;
        public Material fxSoft;
        public Material fxGlow, fxRibbon;
        public Material fxSolid;

        [Header("Kid (Tripo model, Mixamo rig and animations)")]
        public GameObject kidModel;
        public RuntimeAnimatorController kidController;
        public Material kidMaterial;

        [Header("Props (Tripo)")]
        public GameObject tankModel;
        public GameObject dishModel;
        public GameObject drumsModel;
        public GameObject crateModel, benchModel, bucketModel, antennaModel;
        public Material crateMat, benchMat, bucketMat, antennaMat;
        public GameObject plantModel;
        public GameObject stairModel;
        public Material tankMat, dishMat, drumsMat, plantMat, stairMat;

        [Header("Rooftop kit")]
        public Material roofMat;
        public Material plasterMat;
        public Material woodMat;
        public Material fabricMat;
        public Material[] facadeMats;
        public Material[] floorMats;   // concrete, terrazzo, terracotta
        public Material[] wallMats;    // weathered cement walls in three paint colours
        public Material brickMat, capMat, metalMat, decalMat, grimeMat;
        public Material backdropMat;
        public Texture2D[] backdrops;   // one skyline painting per district: residential, old town, market

        [Header("UI")]
        public Sprite logo;
        public Font font;
    }
}
