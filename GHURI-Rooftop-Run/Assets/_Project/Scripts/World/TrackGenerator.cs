using System.Collections.Generic;
using UnityEngine;

namespace Ghuri
{
    public enum ObstacleType { Tank, Parapet, Dish, Laundry }

    public class Roof
    {
        public float z0, z1, h;
        public int laneMask;
        public int district;        // 0 residential, 1 old town, 2 market
        public Transform view;
        public Pool pool;
    }

    public class Obstacle
    {
        public ObstacleType type;
        public int lane;            // -1 = all lanes
        public float z0, z1;
        public float baseY;         // rooftop height under it
        public float top;           // absolute top
        public float bottom;        // absolute bottom (laundry cloth hem); otherwise baseY
        public bool passed, hit;
        public Transform view;
        public Pool pool;
    }

    public class Token
    {
        public int lane;
        public float x, y, z;
        public bool kiteWind;
        public float phase;
        public Transform view;
        public Pool pool;
    }

    public class Prop
    {
        public float zEnd;
        public Transform view;
        public Pool pool;
    }

    public class PigeonFlock
    {
        public float z;
        public bool flying;
        public float t;
        public Transform root;
        public Transform[] birds;
        public Transform[] wingsL, wingsR;
        public Vector3[] vel;
        public Pool pool;
    }

    public struct WallZone
    {
        public float z0, z1, h;
        public int side;
    }

    public struct HintMarker
    {
        public float z;
        public string key;
    }

    /// <summary>
    /// Builds the rooftop track ahead of the player from hand-made chunks (ChunkLibrary) picked by the
    /// DifficultyProfile, and recycles everything behind the player into pools.
    /// </summary>
    public class TrackGenerator
    {
        const float ViewAhead = 120f;
        const float KeepBehind = 25f;

        public readonly List<Roof> Roofs = new List<Roof>(32);
        public readonly List<Obstacle> Obstacles = new List<Obstacle>(128);
        public readonly List<Token> Tokens = new List<Token>(256);
        readonly List<Prop> _props = new List<Prop>(128);
        readonly List<PigeonFlock> _flocks = new List<PigeonFlock>(16);
        readonly List<HintMarker> _hints = new List<HintMarker>(8);
        readonly List<WallZone> _walls = new List<WallZone>(4);
        Pool _runWallL, _runWallR;
        bool _forceBreather;
        /// <summary>Test switch (-ghparkour): ledges and wall runs from the start, often.</summary>
        public bool ParkourTest;

        readonly Stack<Roof> _roofFree = new Stack<Roof>(32);
        readonly Stack<Obstacle> _obsFree = new Stack<Obstacle>(128);
        readonly Stack<Token> _tokFree = new Stack<Token>(256);
        readonly Stack<Prop> _propFree = new Stack<Prop>(128);

        Pool[] _buildingPools, _neighbourPools, _tokenPools;
        Pool _tank, _parapet, _dish, _laundry, _plank, _kiteWind, _wire, _flockPool;
        Pool _drums, _plant, _stair, _tankSmall, _sideLaundry, _decal;
        Pool _crates, _bench, _buckets, _antenna, _dishSmall, _deck;
        Pool[] _plinths, _patches, _grime;
        readonly int[] _lastCluster = { -1, -1 };

        /// <summary>The themed prop groups a rooftop side gets (the guide's "small, coherent arrangement").</summary>
        enum Cluster { WaterCorner, Storage, Sitting, Utility, Garden, Count }
        float[] _neighbourHalfWidth;

        /// <summary>One rooftop look: kit style + floor/wall/facade materials, in one of three districts.</summary>
        class RoofVariant
        {
            public Kit.RoofStyle style;
            public int district;
            public Pool pool;
            public float Extra(int side) => style.terraceSide == side ? style.terraceWidth : 0f;
            public Kit.WallStyle Wall(int side) => side < 0 ? style.left : style.right;
        }
        RoofVariant[] _variants;
        RoofVariant _cur;
        readonly int[] _recent = { -1, -1, -1 };
        int _district, _districtLeft;

        readonly Transform _root;
        readonly Models _models;
        readonly GameAssets _assets;
        readonly RunnerConfig _cfg;
        readonly DifficultyProfile _diff;
        readonly int[] _candidates = new int[64];

        System.Random _rng = new System.Random();
        float _spawnZ;
        float _lastH;
        int _chunkIndex;
        int _lastChunk = -1;
        float _windZoneEnd = -1f;
        bool _tutorial;
        float _distanceOffset;     // track z -> run distance
        float _speedHint;

        public float LaneWidth => _cfg.laneWidth;
        public float LaneX(int lane) => (lane - 1) * _cfg.laneWidth;

        public TrackGenerator(Transform root, Models models, GameAssets assets)
        {
            _root = root;
            _models = models;
            _assets = assets;
            _cfg = assets.runner;
            _diff = assets.difficulty;
            CreatePools();
        }

        void CreatePools()
        {
            var w = _assets.world;
            var a = _assets;
            var kitRng = new System.Random(4242);

            // runnable rooftops: 12 looks in 3 districts (floor, wall paint, wall type, railings, terrace, facade)
            int facades = Mathf.Max(1, a.facadeMats.Length);
            var P = Kit.WallStyle.Plaster; var B = Kit.WallStyle.Brick; var R = Kit.WallStyle.Railing;
            //            district, left, right, floor, wall, pillars, terrace side, hut, tank
            var defs = new (int d, Kit.WallStyle l, Kit.WallStyle r, int floor, int wall, bool pil, int ts, bool hut, bool tank)[]
            {
                (0, P, P, 1, 0, true,  0, false, false),   // residential: terrazzo, cream walls
                (0, P, R, 0, 1, false, 1, true,  false),   //   rose walls, railing, stair hut terrace
                (0, R, P, 1, 2, true,  0, false, false),   //   mint
                (0, P, P, 0, 2, false, -1, true, true),    //   terrace with hut and tank
                (1, B, B, 2, 0, true,  0, false, false),   // old town: terracotta, brick walls
                (1, B, P, 2, 0, false, 1, false, true),
                (1, P, B, 0, 1, true,  -1, true, false),
                (1, B, R, 2, 0, false, 0, false, false),
                (2, R, R, 0, 0, false, -1, true, true),    // market: railings, terraces
                (2, R, P, 1, 1, false, 0, false, false),
                (2, P, R, 0, 2, true,  1, true,  true),
                (2, R, B, 2, 0, false, 0, false, false),
            };
            _variants = new RoofVariant[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                var v = new RoofVariant
                {
                    district = d.d,
                    style = new Kit.RoofStyle
                    {
                        left = d.l, right = d.r, pillars = d.pil,
                        floorTile = d.floor == 2 ? 2.7f : d.floor == 1 ? 3.0f : 4f,
                        terraceSide = d.ts, terraceWidth = d.ts != 0 ? 3.3f : 0f, hut = d.hut, tankStand = d.tank,
                    },
                };
                var mesh = Kit.Building(Models.RoofHalfWidth, Models.ChunkLength, -34f, v.style, "Rooftop" + i);
                var mats = new[] { a.floorMats[d.floor], a.facadeMats[(i * 3) % facades], a.wallMats[d.wall], a.capMat, a.metalMat, a.brickMat };
                v.pool = new Pool("Rooftop", 2, () => PoolFactory.MeshObject("Rooftop", mesh, mats, _root));
                _variants[i] = v;
            }
            _buildingPools = new[] { _variants[0].pool };
            var wl = Kit.RunWall(-1); var wr = Kit.RunWall(1);
            var wallMats = new[] { a.facadeMats[1 % facades], a.capMat };
            var wallMatsR = new[] { a.facadeMats[3 % facades], a.capMat };
            _runWallL = new Pool("RunWall", 5, () => PoolFactory.MeshObject("RunWall", wl, wallMats, _root));
            _runWallR = new Pool("RunWall", 5, () => PoolFactory.MeshObject("RunWall", wr, wallMatsR, _root));
            var decalMesh = Kit.DecalQuad(1.6f, 0.9f, 0.22f, 0.78f);
            _decal = new Pool("Graffiti", 6, () => PoolFactory.MeshObject("Graffiti", decalMesh, a.decalMat, _root));

            // decor props (Tripo), sized in metres
            var blob = _models.Blob;
            _drums = new Pool("Drums", 10, () => PropFactory.Make("Drums", a.drumsModel, a.drumsMat, 0.95f, _root, blob, a.fxSoft, 1.15f, 1.3f));
            _plant = new Pool("Plant", 14, () => PropFactory.Make("Plant", a.plantModel, a.plantMat, 0.8f, _root, blob, a.fxSoft, 1.2f, 0.7f));
            _stair = new Pool("Stair", 4, () => PropFactory.Make("Stair", a.stairModel, a.stairMat, 1.6f, _root, blob, a.fxSoft, 1.0f, 2.0f));
            _tankSmall = new Pool("TankSmall", 6, () => PropFactory.Make("TankSmall", a.tankModel, a.tankMat, 1.5f, _root, blob, a.fxSoft, 1.1f, 1.1f));
            _crates = new Pool("Crates", 6, () => PropFactory.Make("Crates", a.crateModel, a.crateMat, 1.15f, _root, blob, a.fxSoft, 1.1f, 1.05f));
            _bench = new Pool("Bench", 4, () => PropFactory.Make("Bench", a.benchModel, a.benchMat, 0.62f, _root, blob, a.fxSoft, 1.1f, 1.7f));
            _buckets = new Pool("Buckets", 8, () => PropFactory.Make("Buckets", a.bucketModel, a.bucketMat, 0.5f, _root, blob, a.fxSoft, 1.2f, 0.85f));
            _antenna = new Pool("Antenna", 6, () => PropFactory.Make("Antenna", a.antennaModel, a.antennaMat, 2.9f, _root, blob, a.fxSoft, 0.6f, 1.3f));
            _dishSmall = new Pool("DishDecor", 4, () => PropFactory.Make("DishDecor", a.dishModel, a.dishMat, 0.95f, _root, blob, a.fxSoft, 0.9f, 1.0f));
            var deckMesh = Kit.Deck(Models.RoofHalfWidth * 2f - 0.6f, 3.1f);
            _deck = new Pool("Deck", 3, () => PoolFactory.MeshObject("Deck", deckMesh, new[] { a.woodMat }, _root));
            // the grime layer: several weathering variants, one transparent mesh per roof
            if (a.grimeMat != null)
            {
                _grime = new Pool[8];
                for (int i = 0; i < _grime.Length; i++)
                {
                    var gm = GrimeMesh.Build(9001 + i * 37, Models.RoofHalfWidth - Kit.WallW, Models.ChunkLength, _cfg.laneWidth);
                    _grime[i] = new Pool("Grime", 2, () =>
                    {
                        var go = PoolFactory.MeshObject("Grime", gm, a.grimeMat, _root);
                        var mr = go.GetComponent<MeshRenderer>();
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        return go;
                    });
                }
            }
            var plinthMesh = Kit.Plinth(0.95f, 5.2f, 0.26f);
            var patchMesh = Kit.FloorPatch(2.6f, 2.4f, 2.7f);
            _plinths = new Pool[a.floorMats.Length];
            _patches = new Pool[a.floorMats.Length];
            for (int i = 0; i < a.floorMats.Length; i++)
            {
                var fm = a.floorMats[i];
                _plinths[i] = new Pool("Plinth", 4, () => PoolFactory.MeshObject("Plinth", plinthMesh, new[] { fm, a.capMat }, _root));
                _patches[i] = new Pool("Patch", 3, () => PoolFactory.MeshObject("Patch", patchMesh, new[] { fm }, _root));
            }

            // neighbour buildings: kit blocks with a few props on their roofs, baked into each variant
            _neighbourPools = new Pool[6];
            _neighbourHalfWidth = new float[_neighbourPools.Length];
            for (int i = 0; i < _neighbourPools.Length; i++)
            {
                float hw = 2.6f + (float)kitRng.NextDouble() * 1.5f;
                _neighbourHalfWidth[i] = hw;
                float hl = 4f + (float)kitRng.NextDouble() * 3f;
                var mesh = Kit.Neighbour(hw, hl, -46f, "Neighbour" + i);
                var mats = new[] { a.floorMats[i % a.floorMats.Length], a.facadeMats[i % facades], a.wallMats[(i + 1) % a.wallMats.Length] };
                int seed = kitRng.Next();
                _neighbourPools[i] = new Pool("Neighbour", 4, () => MakeNeighbour(mesh, mats, hw, hl, seed));
            }
            _tokenPools = new Pool[_models.Tokens.Length];
            for (int i = 0; i < _tokenPools.Length; i++)
            {
                var m = _models.Tokens[i];
                _tokenPools[i] = new Pool("Token", 24, () => PoolFactory.MeshObject("Token", m, _assets.worldEmissive, _root));
            }
            // obstacles
            _tank = new Pool("Tank", 16, () => PropFactory.Make("Tank", a.tankModel, a.tankMat, 2.5f, _root, blob, a.fxSoft, 1.1f, 1.75f));
            _dish = new Pool("Dish", 12, () => PropFactory.Make("Dish", a.dishModel, a.dishMat, 1.15f, _root, blob, a.fxSoft, 0.9f, 1.2f));
            var parapetMesh = Kit.Parapet();
            var parapetMats = new[] { a.capMat, a.capMat, a.wallMats[0] };
            _parapet = new Pool("Parapet", 16, () => PoolFactory.MeshObject("Parapet", parapetMesh, parapetMats, _root));
            var laundryMeshes = new[] { Kit.Laundry(kitRng, "Laundry0"), Kit.Laundry(kitRng, "Laundry1"), Kit.Laundry(kitRng, "Laundry2") };
            var laundryMats = new[] { a.fabricMat, a.woodMat };
            int lv = 0;
            _laundry = new Pool("Laundry", 6, () => PoolFactory.MeshObject("Laundry", laundryMeshes[lv++ % laundryMeshes.Length], laundryMats, _root));
            int sv = 1;
            _sideLaundry = new Pool("SideLaundry", 6, () => PoolFactory.MeshObject("SideLaundry", laundryMeshes[sv++ % laundryMeshes.Length], laundryMats, _root));
            var plankMesh = Kit.Plank();
            _plank = new Pool("Plank", 6, () => PoolFactory.MeshObject("Plank", plankMesh, new[] { a.woodMat }, _root));
            _kiteWind = new Pool("KiteWind", 2, () => PoolFactory.MeshObject("KiteWind", _models.KiteWind, _assets.worldEmissive, _root));
            _wire = new Pool("Wire", 10, () => PoolFactory.MeshObject("Wire", _models.Wire, w, _root));
            _flockPool = new Pool("Pigeons", 4, CreateFlock);
            for (int i = 0; i < 32; i++) { _roofFree.Push(new Roof()); }
            for (int i = 0; i < 128; i++) { _obsFree.Push(new Obstacle()); _propFree.Push(new Prop()); }
            for (int i = 0; i < 256; i++) { _tokFree.Push(new Token()); }
        }

        Transform MakeNeighbour(Mesh mesh, Material[] mats, float hw, float hl, int seed)
        {
            var t = PoolFactory.MeshObject("Neighbour", mesh, mats, _root);
            var rng = new System.Random(seed);
            var a = _assets;
            var blob = _models.Blob;
            int n = 1 + rng.Next(3);
            for (int i = 0; i < n; i++)
            {
                int kind = rng.Next(6);
                Transform p = kind == 4 && a.antennaModel
                    ? PropFactory.Make("Antenna", a.antennaModel, a.antennaMat, 2.9f, t, blob, a.fxSoft, 0.6f, 1.3f)
                    : kind == 5 && a.crateModel
                    ? PropFactory.Make("Crates", a.crateModel, a.crateMat, 1.15f, t, blob, a.fxSoft, 1.1f, 1.05f)
                    : kind == 3
                    ? PropFactory.Make("Stair", a.stairModel, a.stairMat, 1.6f, t, blob, a.fxSoft, 1.0f, 2.0f)
                    : kind == 0
                    ? PropFactory.Make("Tank", a.tankModel, a.tankMat, 1.8f, t, blob, a.fxSoft, 1.1f, 1.3f)
                    : kind == 1 ? PropFactory.Make("Drums", a.drumsModel, a.drumsMat, 0.95f, t, blob, a.fxSoft, 1.15f, 1.3f)
                                : PropFactory.Make("Plant", a.plantModel, a.plantMat, 0.8f, t, blob, a.fxSoft, 1.2f, 0.7f);
                p.localPosition = new Vector3((float)(rng.NextDouble() * 2 - 1) * (hw - 1f), 0, (float)(rng.NextDouble() * 2 - 1) * (hl - 1f));
                p.localRotation = Quaternion.Euler(0, rng.Next(360), 0);
            }
            return t;
        }

        Transform CreateFlock()
        {
            var root = new GameObject("Pigeons").transform;
            root.SetParent(_root, false);
            var f = root.gameObject.AddComponent<FlockTag>();
            f.flock = new PigeonFlock
            {
                root = root,
                birds = new Transform[5],
                wingsL = new Transform[5],
                wingsR = new Transform[5],
                vel = new Vector3[5],
            };
            for (int i = 0; i < 5; i++)
            {
                var b = PoolFactory.MeshObject("Pigeon", _models.Pigeon, _assets.world, root);
                var wl = PoolFactory.MeshObject("WingL", _models.PigeonWing, _assets.world, b);
                wl.localPosition = new Vector3(-0.08f, 0.18f, 0);
                wl.localRotation = Quaternion.Euler(0, 0, 180f);
                var wr = PoolFactory.MeshObject("WingR", _models.PigeonWing, _assets.world, b);
                wr.localPosition = new Vector3(0.08f, 0.18f, 0);
                f.flock.birds[i] = b; f.flock.wingsL[i] = wl; f.flock.wingsR[i] = wr;
            }
            return root;
        }

        // ------------------------------------------------------------------ run lifecycle

        public void Reset(int seed, bool tutorial)
        {
            ReleaseAll();
            _rng = new System.Random(seed);
            _tutorial = tutorial;
            _spawnZ = -30f;
            _lastH = 0f;
            _chunkIndex = 0;
            _lastChunk = -1;
            _windZoneEnd = -1f;
            _distanceOffset = 0f;
            _forceBreather = false;
            _walls.Clear();
            _cur = _variants[0];
            _district = 0;
            _districtLeft = 10;
            for (int i = 0; i < _recent.Length; i++) _recent[i] = -1;
            // a long starting roof behind and under the player
            AddRoof(-30f, 0f, 0f, 7, true);
            _spawnZ = 0f;
            SpawnUntil(0f);
        }

        public void Tick(float playerZ, float runDistance, float speed, float dt, bool kiteWind, Vector3 playerPos)
        {
            _distanceOffset = runDistance - playerZ;
            _speedHint = speed;
            SpawnUntil(playerZ);
            Recycle(playerZ);
            AnimateTokens(dt, kiteWind, playerPos);
            AnimateFlocks(playerZ, dt);
        }

        void SpawnUntil(float playerZ)
        {
            int guard = 0;
            while (_spawnZ < playerZ + ViewAhead && guard++ < 8)
                SpawnChunk();
        }

        // ------------------------------------------------------------------ queries

        /// <summary>Rooftop height under (lane, z), or NegativeInfinity over a gap.</summary>
        public float GroundAt(int lane, float z)
        {
            float best = float.NegativeInfinity;
            int bit = 1 << lane;
            for (int i = 0; i < Roofs.Count; i++)
            {
                var r = Roofs[i];
                if (z >= r.z0 && z <= r.z1 && (r.laneMask & bit) != 0 && r.h > best) best = r.h;
            }
            return best;
        }

        /// <summary>True if (lane, z) is over a wall-run gap next to its wall; h = the roof height it starts from.</summary>
        public bool WallRunAt(int lane, float z, out float h) => WallRunAt(lane, z, out h, out _, out _);

        /// <summary>As above, with the gap's start and end along z.</summary>
        public bool WallRunAt(int lane, float z, out float h, out float z0, out float z1)
        {
            for (int i = 0; i < _walls.Count; i++)
            {
                var w = _walls[i];
                if (z >= w.z0 && z <= w.z1 && lane == (w.side < 0 ? 0 : 2)) { h = w.h; z0 = w.z0; z1 = w.z1; return true; }
            }
            h = 0f; z0 = z1 = 0f;
            return false;
        }

        /// <summary>A wall-run gap starting within range ahead of z (for the test autopilot).</summary>
        public bool WallRunAhead(float z, float range, out int side)
        {
            for (int i = 0; i < _walls.Count; i++)
                if (_walls[i].z1 > z && _walls[i].z0 - z < range) { side = _walls[i].side; return true; }
            side = 0;
            return false;
        }

        /// <summary>The district of the rooftop at z, or -1 over a gap.</summary>
        public int DistrictAt(float z)
        {
            for (int i = 0; i < Roofs.Count; i++)
                if (z >= Roofs[i].z0 && z <= Roofs[i].z1) return Roofs[i].district;
            return -1;
        }

        public bool AnyGroundAt(float z)
        {
            for (int i = 0; i < Roofs.Count; i++)
                if (z >= Roofs[i].z0 && z <= Roofs[i].z1 && Roofs[i].laneMask == 7) return true;
            return false;
        }

        public string HintAhead(float playerZ, float range)
        {
            for (int i = 0; i < _hints.Count; i++)
            {
                float d = _hints[i].z - playerZ;
                if (d > 0 && d < range + 8f) return _hints[i].key;   // shown a little earlier: ~3 s at the start speed
            }
            return null;
        }

        public void ReleaseToken(Token t)
        {
            t.pool.Release(t.view);
            Tokens.Remove(t);
            _tokFree.Push(t);
        }

        // ------------------------------------------------------------------ spawning

        void SpawnChunk()
        {
            float dist = Mathf.Max(0f, _spawnZ + _distanceOffset);
            float speed = _diff.SpeedAt(dist);
            float jumpDist = speed * _cfg.jumpTime;

            // --- connection to the next rooftop
            float gap = 0f;
            float newH = _lastH;
            bool planks = false;
            if (_chunkIndex > 0)
            {
                if (_tutorial && _chunkIndex < ChunkLibrary.Tutorial.Length + 2)
                {
                    // tutorial: two easy gaps, each into an open roof, otherwise flush
                    if (_chunkIndex == 5 || _chunkIndex == 9)
                        gap = Mathf.Max(MinJumpGap, jumpDist * 0.42f);
                }
                else
                {
                    double r = _rng.NextDouble();
                    double special = _rng.NextDouble();
                    float pt = ParkourTest ? 0f : 1f;
                    if (dist > (_diff.tutorialDistance + 120f) * pt && special < (ParkourTest ? 0.3 : 0.09))
                    {
                        // wall-run gap: too wide to jump, with a tall building wall along one side
                        gap = Mathf.Max(_diff.minGap + 4f, jumpDist * 1.5f);
                        AddWallRun(_spawnZ, gap, _lastH, _rng.NextDouble() < 0.5 ? -1 : 1);
                        _forceBreather = true;
                    }
                    else if (dist > _diff.tutorialDistance * pt && special < (ParkourTest ? 0.6 : 0.21) && _lastH < 1.0f)
                    {
                        // a ledge: the next roof is a storey-and-a-bit higher, flush; jump and pull yourself up
                        newH = _lastH + 1.3f + (float)_rng.NextDouble() * 0.5f;
                        AddHint(_spawnZ - 2f, "climb");
                        // tokens lead up the ledge
                        for (int k = 0; k < 3; k++) AddToken(1, _spawnZ - 3.2f + k * 1.6f, _lastH + 1.2f + k * 0.55f, false);
                        _forceBreather = true;
                    }
                    else if (r < _diff.GapChance(dist) && dist > 90f)   // no gaps in the first ~10 s of any run
                    {
                        // never a crack you could step over: a gap is always clearly a jump
                        float frac = Mathf.Max(MinGapFraction, _diff.GapFraction(dist));
                        gap = Mathf.Max(Mathf.Max(_diff.minGap, MinJumpGap), jumpDist * frac);
                        // step up only on short gaps (you are still rising), steps down any time.
                        // Low roofs lean towards stepping up so the skyline doesn't sink over a long run.
                        double s = _rng.NextDouble();
                        double upChance = _lastH < -0.6f ? 0.6 : 0.3;
                        if (frac <= 0.45f && s < upChance) newH = _lastH + 0.5f + (float)_rng.NextDouble() * 0.2f;
                        else if (s < upChance + 0.3 && _lastH > -1.0f) newH = _lastH - (0.6f + (float)_rng.NextDouble() * 0.6f);
                    }
                    else if (r < _diff.GapChance(dist) + _diff.plankChance && dist > _diff.tutorialDistance)
                    {
                        planks = true;
                        gap = Mathf.Clamp(jumpDist * 0.5f, 3f, 6f);
                    }
                    else
                    {
                        // flush roofs: small steps the runner takes in stride (up to 0.3 m up, 0.5 m down)
                        double s = _rng.NextDouble();
                        if (s < 0.25 && _lastH < 1.0f) newH = _lastH + 0.3f;
                        else if (s < 0.5 && _lastH > -1.0f) newH = _lastH - 0.5f;
                    }
                }
                newH = Mathf.Clamp(newH, -1.6f, 2.8f);
            }

            if (gap > 0f)
            {
                if (planks)
                {
                    int lane = _rng.Next(3);
                    int mask = 1 << lane;
                    if (_rng.NextDouble() < 0.5) mask |= 1 << ((lane + 1 + _rng.Next(2)) % 3);
                    for (int l = 0; l < 3; l++)
                    {
                        if ((mask & (1 << l)) == 0) continue;
                        var t = _plank.Get();
                        t.position = new Vector3(LaneX(l), _lastH, _spawnZ);
                        t.localScale = new Vector3(1f, 1f, gap);
                        AddRoofRecord(_spawnZ, _spawnZ + gap, _lastH, 1 << l, t, _plank);
                        // tokens along the plank
                        for (float z = _spawnZ + 0.8f; z < _spawnZ + gap - 0.4f; z += 1.6f)
                            AddToken(l, z, _lastH + 0.9f, false);
                    }
                    newH = _lastH;
                }
                else if (_walls.Count > 0 && Mathf.Abs(_walls[_walls.Count - 1].z0 - _spawnZ) < 0.01f)
                {
                    // wall run: its tokens are laid by AddWallRun
                }
                else
                {
                    // token arc over the gap in the middle lane, following the jump
                    float mid = _spawnZ + gap * 0.5f;
                    for (int k = -2; k <= 2; k++)
                    {
                        float z = mid + k * (jumpDist * 0.18f);
                        float f = Mathf.Clamp01(0.5f + k * 0.18f);
                        float y = Mathf.Max(_lastH, newH) + 0.9f + 4f * _cfg.jumpHeight * f * (1f - f) * 0.85f;
                        AddToken(1, z, y, false);
                    }
                }
                _spawnZ += gap;
            }

            // --- pick the chunk
            ChunkLibrary.Chunk chunk;
            bool mirror = _rng.NextDouble() < 0.5;
            if (_chunkIndex == 0)
            {
                chunk = ChunkLibrary.Breather;
            }
            else if (_tutorial && _chunkIndex - 1 < ChunkLibrary.Tutorial.Length)
            {
                chunk = ChunkLibrary.Tutorial[_chunkIndex - 1];
                mirror = false;
            }
            else if (dist > _diff.kiteWindFirstDistance && _spawnZ > _windZoneEnd + 60f && _rng.NextDouble() < _diff.kiteWindChance)
            {
                chunk = FindChunk("kite-wind");
            }
            else if (_forceBreather || _rng.NextDouble() < _diff.BreatherChance(dist)
                     || (dist < _diff.tutorialDistance + 60f && _chunkIndex % 2 == 0))   // the opening of every run: every other roof is calm
            {
                // a calm roof after a climb or a wall run, so the landing is never a blind obstacle
                chunk = ChunkLibrary.Breather;
                _forceBreather = false;
            }
            else
            {
                chunk = PickChunk(_diff.TierAt(dist));
            }

            float z0 = _spawnZ;
            _cur = PickVariant();
            var bt = _cur.pool.Get();
            bt.position = new Vector3(0, newH, z0);
            AddRoofRecord(z0, z0 + Models.ChunkLength, newH, 7, bt, _cur.pool);
            PlaceChunkContents(chunk, z0, newH, mirror, speed);
            PlaceDecor(z0, newH);

            _lastH = newH;
            _spawnZ = z0 + Models.ChunkLength;
            _chunkIndex++;
        }

        /// <summary>
        /// The next rooftop look: from the current district (it changes every 8-14 roofs), never one of the last
        /// three, and now and then a look from a neighbouring district so the change is gradual.
        /// </summary>
        RoofVariant PickVariant()
        {
            if (--_districtLeft <= 0)
            {
                _district = (_district + 1 + _rng.Next(2)) % 3;
                _districtLeft = 8 + _rng.Next(7);
            }
            int district = _rng.NextDouble() < 0.15 ? _rng.Next(3) : _district;
            int n = 0;
            for (int i = 0; i < _variants.Length; i++)
            {
                if (_variants[i].district != district) continue;
                if (i == _recent[0] || i == _recent[1] || i == _recent[2]) continue;
                _candidates[n++] = i;
            }
            if (n == 0) for (int i = 0; i < _variants.Length; i++) if (i != _recent[0]) _candidates[n++] = i;
            int pick = _candidates[_rng.Next(n)];
            _recent[2] = _recent[1]; _recent[1] = _recent[0]; _recent[0] = pick;
            return _variants[pick];
        }

        /// <summary>x of the middle of the wall on one side of the current roof.</summary>
        float WallX(int side) => side * (Models.RoofHalfWidth + _cur.Extra(side) - Kit.WallW * 0.5f);

        ChunkLibrary.Chunk FindChunk(string name)
        {
            var all = ChunkLibrary.All;
            for (int i = 0; i < all.Length; i++) if (all[i].name == name) return all[i];
            return ChunkLibrary.Breather;
        }

        ChunkLibrary.Chunk PickChunk(int tier)
        {
            var all = ChunkLibrary.All;
            int n = 0;
            tier = Mathf.Max(1, tier); // after the tutorial, the opening stretch uses tier 1 (not only breathers)
            int minTier = Mathf.Max(1, tier - 1);
            for (int i = 0; i < all.Length && n < _candidates.Length; i++)
            {
                var c = all[i];
                if (c.tier < minTier || c.tier > tier || c.name == "kite-wind" || i == _lastChunk) continue;
                _candidates[n++] = i;
            }
            if (n == 0) return ChunkLibrary.Breather;
            int pick = _candidates[_rng.Next(n)];
            _lastChunk = pick;
            return all[pick];
        }

        void PlaceChunkContents(ChunkLibrary.Chunk chunk, float z0, float h, bool mirror, float speed)
        {
            bool hintPlaced = false;
            for (int r = 0; r < chunk.rows.Length; r++)
            {
                string row = chunk.rows[r];
                float zc = z0 + r * 2f + 1f;
                bool laundryRow = row.IndexOf('L') >= 0;
                if (laundryRow)
                {
                    var t = _laundry.Get();
                    t.position = new Vector3(0, h, zc);
                    AddObstacle(ObstacleType.Laundry, -1, zc, h, t, _laundry);
                    if (chunk.hint != null && !hintPlaced) { AddHint(zc, chunk.hint); hintPlaced = true; }
                    continue;
                }
                for (int c = 0; c < 3; c++)
                {
                    char ch = row[c];
                    int lane = mirror ? 2 - c : c;
                    float x = LaneX(lane);
                    switch (ch)
                    {
                        case 'o': AddToken(lane, zc, h + 0.9f, false); break;
                        case '^': AddToken(lane, zc, h + _cfg.glideHeight + 0.9f, false); break;
                        case 'K':
                            AddToken(lane, zc, h + 1.1f, true);
                            _windZoneEnd = zc + speed * (_cfg.kiteWindDuration + 0.5f);
                            if (chunk.hint != null && !hintPlaced) { AddHint(zc, chunk.hint); hintPlaced = true; }
                            break;
                        case 'T':
                        {
                            var t = _tank.Get();
                            t.position = new Vector3(x, h, zc);
                            t.rotation = Quaternion.Euler(0, _rng.Next(360), 0);
                            AddObstacle(ObstacleType.Tank, lane, zc, h, t, _tank);
                            break;
                        }
                        case 'P':
                        case 'p':
                        {
                            var t = _parapet.Get();
                            t.position = new Vector3(x, h, zc);
                            AddObstacle(ObstacleType.Parapet, lane, zc, h, t, _parapet);
                            if (ch == 'p') AddArc(lane, zc, h, 0.72f);
                            break;
                        }
                        case 'D':
                        case 'd':
                        {
                            var t = _dish.Get();
                            t.position = new Vector3(x, h, zc);
                            t.rotation = Quaternion.Euler(0, 180f + (_rng.Next(40) - 20), 0);
                            AddObstacle(ObstacleType.Dish, lane, zc, h, t, _dish);
                            if (ch == 'd') AddArc(lane, zc, h, 1.0f);
                            break;
                        }
                        case 'B':
                            AddFlock(zc, h, lane == 0 ? -1 : 1);
                            break;
                    }
                    if (chunk.hint != null && !hintPlaced && (ch == 'T' || ch == 'P' || ch == 'p'))
                    {
                        AddHint(zc, chunk.hint);
                        hintPlaced = true;
                    }
                }
            }

            // inside a Kite Wind zone: a high line of tokens to glide through
            if (z0 < _windZoneEnd)
            {
                for (float z = z0 + 1f; z < Mathf.Min(z0 + Models.ChunkLength, _windZoneEnd); z += 2.5f)
                    AddToken(1, z, h + _cfg.glideHeight + 0.9f, false);
            }
        }

        /// <summary>The wall beside a wall-run gap, built from facade segments, plus its token line and hint.</summary>
        void AddWallRun(float z0, float gap, float h, int side)
        {
            _walls.Add(new WallZone { z0 = z0, z1 = z0 + gap, h = h, side = side });
            var pool = side < 0 ? _runWallL : _runWallR;
            float x = side * Kit.RunWallFace;
            for (float z = z0 - 0.4f; z < z0 + gap + 0.4f; z += Kit.RunWallSeg)
            {
                var t = pool.Get();
                t.position = new Vector3(x, h, z);
                float len = Mathf.Min(Kit.RunWallSeg, z0 + gap + 0.4f - z);
                t.localScale = new Vector3(1f, 1f, len / Kit.RunWallSeg);
                AddProp(t, pool, z + len);
            }
            // graffiti on the wall, at running height, as a "this way" sign
            var g = _decal.Get();
            g.position = new Vector3(x - side * 0.02f, h + 1.0f, z0 + gap * 0.5f);
            g.rotation = Quaternion.Euler(0, side < 0 ? -90f : 90f, 0);
            g.localScale = Vector3.one * 1.5f;
            AddProp(g, _decal, z0 + gap);
            // tokens: into the wall lane before the edge, then along the wall
            int lane = side < 0 ? 0 : 2;
            for (float z = z0 - 7f; z < z0; z += 1.75f) AddToken(lane, z, h + 0.9f, false);
            for (float z = z0 + 1.2f; z < z0 + gap - 0.6f; z += 1.6f)
            {
                float f = (z - z0) / gap;
                AddToken(lane, z, h + 1.5f + 0.9f * Mathf.Sin(f * Mathf.PI), false);
            }
            AddHint(z0 - 4f, "wallrun");
        }

        // A gap narrower than this reads as a crack you could step over, and running into it felt like a bump.
        const float MinJumpGap = 2.6f, MinGapFraction = 0.42f;

        /// <summary>Test switch (-ghcluster N): every rooftop side gets cluster N.</summary>
        public int ForceCluster = -1;

        int PickCluster(int side)
        {
            if (ForceCluster >= 0) return ForceCluster;
            int si = side < 0 ? 0 : 1, other = 1 - si;
            int k;
            int guard = 0;
            do { k = _rng.Next((int)Cluster.Count); }
            while ((k == _lastCluster[si] || k == _lastCluster[other] || !ClusterAvailable(k)) && ++guard < 12);
            _lastCluster[si] = k;
            return k;
        }

        bool ClusterAvailable(int k)
        {
            var a = _assets;
            switch ((Cluster)k)
            {
                case Cluster.Storage: return a.crateModel != null;
                case Cluster.Sitting: return a.benchModel != null;
                case Cluster.Utility: return a.antennaModel != null;
                default: return true;
            }
        }

        /// <summary>Put one prop at (side, z) beside the lanes. x is measured from the lane edge out to the wall.</summary>
        void Put(Pool pool, int side, float inset, float z, float y, float scale, float yaw, float keep = 2f)
        {
            if (pool == null) return;
            var t = pool.Get();
            float wallIn = Models.RoofHalfWidth - Kit.WallW;          // inner face of the side wall
            t.position = new Vector3(side * (wallIn - inset), y, z);
            t.rotation = Quaternion.Euler(0, yaw, 0);
            t.localScale = Vector3.one * scale;
            AddProp(t, pool, z + keep);
        }

        float Yaw(float baseYaw, float jitter) => baseYaw + (float)(_rng.NextDouble() * 2 - 1) * jitter;

        /// <summary>
        /// One themed group of props, packed along the wall from z (about 4-5 m long), sometimes on a raised tiled
        /// platform. Everything stays outside |x| = 2.7 so the three lanes read clearly.
        /// </summary>
        void PlaceCluster(int side, int kind, float z, float h, bool small = false)
        {
            float y = h;
            bool plinth = !small && (kind == (int)Cluster.Garden || kind == (int)Cluster.Storage || _rng.NextDouble() < 0.3);
            if (plinth)
            {
                int fi = _rng.Next(_plinths.Length);
                var p = _plinths[fi].Get();
                p.position = new Vector3(side * (Models.RoofHalfWidth - Kit.WallW - 0.48f), h, z - 0.3f);
                AddProp(p, _plinths[fi], z + 5.2f);
                y = h + 0.26f;
            }
            float face = side < 0 ? 90f : -90f;   // a prop "facing" the lanes
            switch ((Cluster)kind)
            {
                case Cluster.WaterCorner:   // the guide's rooftop A: water tank, two plants (laundry hangs nearby)
                    Put(_tankSmall, side, 0.45f, z + 0.8f, y, 0.7f, Yaw(0, 180));
                    Put(_plant, side, 0.4f, z + 2.3f, y, 0.95f, Yaw(0, 180));
                    if (!small) Put(_plant, side, 0.55f, z + 3.2f, y, 0.75f, Yaw(0, 180));
                    if (!small) Put(_buckets, side, 0.4f, z + 4.1f, y, 0.9f, Yaw(face, 40));
                    break;
                case Cluster.Storage:       // rooftop B: crates, a dish, buckets
                    Put(_crates, side, 0.5f, z + 0.7f, y, small ? 0.8f : 1.0f, Yaw(face, 25));
                    if (!small) Put(_dishSmall, side, 0.45f, z + 2.4f, y, 1f, Yaw(face + 20, 20));
                    Put(_buckets, side, 0.35f, z + (small ? 1.8f : 3.6f), y, 0.85f, Yaw(0, 180));
                    break;
                case Cluster.Sitting:       // rooftop C: a bench, pots at its ends, a bucket
                    Put(_plant, side, 0.4f, z + 0.3f, y, 0.85f, Yaw(0, 180));
                    Put(_bench, side, 0.45f, z + 1.6f, y, 1f, Yaw(BenchYaw, 6), 3f);
                    Put(_plant, side, 0.4f, z + 3.0f, y, 0.75f, Yaw(0, 180));
                    if (!small) Put(_buckets, side, 0.35f, z + 4.0f, y, 0.8f, Yaw(0, 180));
                    break;
                case Cluster.Utility:       // drums, a tank and the TV antenna against the wall
                    Put(_drums, side, 0.5f, z + 0.7f, y, 0.95f, Yaw(0, 180));
                    if (!small) Put(_antenna, side, 0.22f, z + 2.0f, y, 1f, Yaw(face, 30), 3f);
                    Put(_tankSmall, side, 0.45f, z + (small ? 2.0f : 3.4f), y, 0.65f, Yaw(0, 180));
                    break;
                default:                    // a little rooftop garden: pots of different sizes and a bucket
                    {
                        int n = small ? 2 : 4;
                        for (int i = 0; i < n; i++)
                            Put(_plant, side, 0.3f + (i % 2) * 0.28f, z + 0.4f + i * 1.0f, y, 0.65f + (float)_rng.NextDouble() * 0.45f, Yaw(0, 180));
                        Put(_buckets, side, 0.35f, z + 0.4f + n * 1.0f, y, 0.75f, Yaw(0, 180));
                        break;
                    }
            }
        }

        /// <summary>Yaw that lines the bench model's long side up with the wall (checked in the screenshots).</summary>
        const float BenchYaw = 90f;   // the Tripo bench is long along its x axis

        void AddArc(int lane, float zc, float h, float obstacleTop)
        {
            for (int k = -1; k <= 1; k++)
            {
                float y = h + obstacleTop + 0.75f + (k == 0 ? 0.5f : 0f);
                AddToken(lane, zc + k * 1.6f, y, false);
            }
        }

        void PlaceDecor(float z0, float h)
        {
            // weathering over the floor: moss, damp stains, dirt, algae along the wall bases
            if (_grime != null)
            {
                var gp = _grime[_rng.Next(_grime.Length)];
                var g = gp.Get();
                bool turn = _rng.NextDouble() < 0.5;
                g.position = new Vector3(0f, h, turn ? z0 + Models.ChunkLength : z0);
                g.rotation = Quaternion.Euler(0f, turn ? 180f : 0f, 0f);
                AddProp(g, gp, z0 + Models.ChunkLength);
            }

            // props along both walls, outside the lanes, so every rooftop looks lived in
            for (int side = -1; side <= 1; side += 2)
            {
                // laundry hung along the wall, and big potted plants standing on top of it
                if (_rng.NextDouble() < 0.5)
                {
                    var lt = _sideLaundry.Get();
                    float lz = z0 + 5f + (float)_rng.NextDouble() * 10f;
                    lt.position = new Vector3(side * (_cur.Extra(side) > 0 ? 3.6f : 3.25f), h, lz);
                    lt.rotation = Quaternion.Euler(0, 90f, 0);
                    lt.localScale = new Vector3(0.8f + (float)_rng.NextDouble() * 0.25f, 1f, 1f);
                    AddProp(lt, _sideLaundry, lz + 4f);
                }
                bool flatTop = _cur.Wall(side) != Kit.WallStyle.Railing;
                int pots = flatTop ? _rng.Next(3) : 0;
                for (int i = 0; i < pots; i++)
                {
                    var pt = _plant.Get();
                    float pz = z0 + 1f + (float)_rng.NextDouble() * 18f;
                    pt.position = new Vector3(WallX(side), h + Kit.CapTop, pz);
                    pt.rotation = Quaternion.Euler(0, _rng.Next(360), 0);
                    pt.localScale = Vector3.one * (0.75f + (float)_rng.NextDouble() * 0.3f);
                    AddProp(pt, _plant, pz + 1f);
                }

                // Bangla graffiti on the inside of a wall, between the pillars
                if (flatTop && _rng.NextDouble() < 0.35)
                {
                    var g = _decal.Get();
                    // between pillars; never behind the terrace stair hut (z 3-6.4)
                    bool hutHere = _cur.style.terraceSide == side && _cur.style.hut;
                    float gz = z0 + 5f * (hutHere ? 2 + _rng.Next(2) : 1 + _rng.Next(3));
                    float face = WallX(side) - side * (Kit.WallW * 0.5f + 0.012f);
                    g.position = new Vector3(face, h + 0.04f, gz);
                    g.rotation = Quaternion.Euler(0, side < 0 ? -90f : 90f, 0);
                    AddProp(g, _decal, gz + 1f);
                }

                // the terrace: a tank up on its stand and a few pots and drums
                if (_cur.style.terraceSide == side)
                {
                    if (_cur.style.tankStand)
                    {
                        var tk = _tankSmall.Get();
                        var spot = Kit.TankStandSpot(Models.RoofHalfWidth, _cur.style);
                        tk.position = new Vector3(spot.x, h + spot.y, z0 + spot.z);
                        tk.rotation = Quaternion.Euler(0, _rng.Next(360), 0);
                        tk.localScale = Vector3.one * 1.15f;
                        AddProp(tk, _tankSmall, z0 + spot.z + 2f);
                    }
                    float tx = side * (Models.RoofHalfWidth + 0.9f + (float)_rng.NextDouble() * 1.6f);
                    for (float tz = z0 + 8f; tz < z0 + 12f; tz += 1.3f)
                    {
                        var pool = _rng.NextDouble() < 0.5 ? _plant : _drums;
                        var pt = pool.Get();
                        pt.position = new Vector3(tx + (float)(_rng.NextDouble() - 0.5) * 0.6f, h, tz);
                        pt.rotation = Quaternion.Euler(0, _rng.Next(360), 0);
                        pt.localScale = Vector3.one * (0.85f + (float)_rng.NextDouble() * 0.3f);
                        AddProp(pt, pool, tz + 1f);
                    }
                }

                // a themed cluster beside the lanes (outside them); on a terrace side the terrace has its own set
                if (_cur.style.terraceSide != side)
                {
                    int kind = PickCluster(side);
                    float cz = z0 + 1.5f + (float)_rng.NextDouble() * 9f;
                    PlaceCluster(side, kind, cz, h);
                    // sometimes a small second group at the far end of the roof
                    if (cz < z0 + 8f && _rng.NextDouble() < 0.55)
                        PlaceCluster(side, _rng.NextDouble() < 0.5 ? (int)Cluster.Garden : (int)Cluster.Storage, z0 + 14.5f + (float)_rng.NextDouble() * 2f, h, true);
                }
            }

            // floor variety laid into the route: wooden decking or a repaired patch of another floor (visual only)
            double fr = _rng.NextDouble();
            if (fr < 0.28)
            {
                var d = _deck.Get();
                float dz = z0 + 3f + (float)_rng.NextDouble() * 12f;
                d.position = new Vector3(0, h, dz);
                AddProp(d, _deck, dz + 3.2f);
            }
            else if (fr < 0.55)
            {
                int fi = (_rng.Next(_patches.Length));
                var pool = _patches[fi];
                var p = pool.Get();
                float pz = z0 + 2f + (float)_rng.NextDouble() * 14f;
                p.position = new Vector3((_rng.Next(3) - 1) * 1.6f, h, pz);
                p.localScale = new Vector3(0.7f + (float)_rng.NextDouble() * 0.6f, 1f, 0.7f + (float)_rng.NextDouble() * 0.7f);
                AddProp(p, pool, pz + 3.5f);
            }

            // neighbour buildings either side
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 2; k++)
                {
                    int v = _rng.Next(_neighbourPools.Length);
                    var pool = _neighbourPools[v];
                    var t = pool.Get();
                    // neighbours crowd right up to the path, mostly near our roof level (Old Dhaka is dense)
                    float x = side * (Models.RoofHalfWidth + _cur.Extra(side) + _neighbourHalfWidth[v] + 0.25f + (float)_rng.NextDouble() * 1.5f);
                    float y = h + (float)(_rng.NextDouble() * 5.0 - 3.2);
                    float z = z0 + k * 10.5f + (float)_rng.NextDouble() * 2f;
                    t.position = new Vector3(x, y, z);
                    AddProp(t, pool, z + 14f);
                }
                // midground: a second, taller row further out, so the gap to the painted skyline is filled
                {
                    int v = _rng.Next(_neighbourPools.Length);
                    var pool = _neighbourPools[v];
                    var t = pool.Get();
                    float x = side * (Models.RoofHalfWidth + _cur.Extra(side) + 9.5f + _neighbourHalfWidth[v] + (float)_rng.NextDouble() * 5f);
                    float y = h + 0.5f + (float)_rng.NextDouble() * 6.5f;
                    float z = z0 + 4f + (float)_rng.NextDouble() * 12f;
                    t.position = new Vector3(x, y, z);
                    AddProp(t, pool, z + 24f);
                }
            }
            // overhead wires are painted into the skyline backdrop; none in 3D
            int wires = 0;
            for (int i = 0; i < wires; i++)
            {
                var t = _wire.Get();
                float z = z0 + 3f + (float)_rng.NextDouble() * 14f;
                t.position = new Vector3(0, h + 6.6f + (float)_rng.NextDouble() * 1.5f, z);
                t.rotation = Quaternion.Euler(0, (float)(_rng.NextDouble() * 30 - 15), (float)(_rng.NextDouble() * 6 - 3));
                t.localScale = new Vector3(9.5f, 1f + (float)_rng.NextDouble(), 1f);
                AddProp(t, _wire, z + 3f);
            }
        }

        // ------------------------------------------------------------------ records

        void AddRoof(float z0, float z1, float h, int mask, bool withView)
        {
            Transform view = null; Pool pool = null;
            if (withView)
            {
                pool = _buildingPools[0];
                view = pool.Get();
                view.position = new Vector3(0, h, z0);
                view.localScale = new Vector3(1f, 1f, (z1 - z0) / Models.ChunkLength);
            }
            AddRoofRecord(z0, z1, h, mask, view, pool);
        }

        void AddRoofRecord(float z0, float z1, float h, int mask, Transform view, Pool pool)
        {
            var r = _roofFree.Count > 0 ? _roofFree.Pop() : new Roof();
            r.z0 = z0; r.z1 = z1; r.h = h; r.laneMask = mask; r.view = view; r.pool = pool; r.district = _district;
            Roofs.Add(r);
        }

        void AddObstacle(ObstacleType type, int lane, float zc, float h, Transform view, Pool pool)
        {
            var o = _obsFree.Count > 0 ? _obsFree.Pop() : new Obstacle();
            o.type = type; o.lane = lane; o.baseY = h; o.view = view; o.pool = pool;
            o.passed = false; o.hit = false;
            switch (type)
            {
                case ObstacleType.Tank: o.z0 = zc - 0.8f; o.z1 = zc + 0.8f; o.top = h + 2.65f; o.bottom = h; break;
                case ObstacleType.Parapet: o.z0 = zc - 0.22f; o.z1 = zc + 0.22f; o.top = h + 0.72f; o.bottom = h; break;
                case ObstacleType.Dish: o.z0 = zc - 0.45f; o.z1 = zc + 0.45f; o.top = h + 1.0f; o.bottom = h; break;
                case ObstacleType.Laundry: o.z0 = zc - 0.12f; o.z1 = zc + 0.12f; o.top = h + 2.0f; o.bottom = h + 1.05f; break;
            }
            Obstacles.Add(o);
        }

        void AddToken(int lane, float z, float y, bool kiteWind)
        {
            var t = _tokFree.Count > 0 ? _tokFree.Pop() : new Token();
            t.lane = lane; t.x = LaneX(lane); t.y = y; t.z = z; t.kiteWind = kiteWind;
            t.phase = (float)_rng.NextDouble() * 6.28f;
            t.pool = kiteWind ? _kiteWind : _tokenPools[_rng.Next(_tokenPools.Length)];
            t.view = t.pool.Get();
            t.view.position = new Vector3(t.x, y, z);
            t.view.localScale = Vector3.one * (kiteWind ? 1.4f : 1.15f);
            Tokens.Add(t);
        }

        void AddProp(Transform view, Pool pool, float zEnd)
        {
            var p = _propFree.Count > 0 ? _propFree.Pop() : new Prop();
            p.view = view; p.pool = pool; p.zEnd = zEnd;
            _props.Add(p);
        }

        void AddHint(float z, string key)
        {
            if (!_tutorial && key != "glide" && key != "climb" && key != "wallrun") return;
            _hints.Add(new HintMarker { z = z, key = key });
        }

        void AddFlock(float z, float h, int side)
        {
            var t = _flockPool.Get();
            var f = t.GetComponent<FlockTag>().flock;
            f.pool = _flockPool;
            f.z = z;
            f.flying = false;
            f.t = 0;
            t.position = new Vector3(WallX(side), h + (_cur.Wall(side) == Kit.WallStyle.Railing ? 1.03f : Kit.CapTop), z);
            for (int i = 0; i < f.birds.Length; i++)
            {
                f.birds[i].localPosition = new Vector3(0, 0, (i - 2) * 0.45f + (float)_rng.NextDouble() * 0.1f);
                f.birds[i].localRotation = Quaternion.Euler(0, side * 90f + (float)(_rng.NextDouble() * 60 - 30), 0);
                f.wingsL[i].localRotation = Quaternion.Euler(0, 0, 175f);
                f.wingsR[i].localRotation = Quaternion.Euler(0, 0, 5f);
                f.vel[i] = new Vector3(side * (2f + (float)_rng.NextDouble() * 3f), 4f + (float)_rng.NextDouble() * 3f, 2f + (float)_rng.NextDouble() * 6f);
            }
            _flocks.Add(f);
        }

        // ------------------------------------------------------------------ per-frame

        public event System.Action<Vector3> PigeonsTookOff;

        void AnimateTokens(float dt, bool kiteWind, Vector3 playerPos)
        {
            float time = Time.time;
            for (int i = 0; i < Tokens.Count; i++)
            {
                var t = Tokens[i];
                float dz = t.z - playerPos.z;
                if (dz > 60f) continue;
                if (kiteWind && !t.kiteWind && dz < 8f && dz > -1f)
                {
                    // Kite Wind magnet
                    t.x = Mathf.MoveTowards(t.x, playerPos.x, dt * 10f);
                    t.y = Mathf.MoveTowards(t.y, playerPos.y + 0.9f, dt * 10f);
                }
                float bob = Mathf.Sin(time * 3f + t.phase) * 0.08f;
                t.view.SetPositionAndRotation(new Vector3(t.x, t.y + bob, t.z), Quaternion.Euler(0, time * 160f + t.phase * 57f, 0));
            }
        }

        void AnimateFlocks(float playerZ, float dt)
        {
            for (int i = 0; i < _flocks.Count; i++)
            {
                var f = _flocks[i];
                if (!f.flying)
                {
                    if (playerZ > f.z - 8f)
                    {
                        f.flying = true;
                        PigeonsTookOff?.Invoke(f.root.position);
                    }
                    else
                    {
                        // idle pecking
                        for (int b = 0; b < f.birds.Length; b++)
                        {
                            var lp = f.birds[b].localPosition;
                            lp.y = Mathf.Max(0, Mathf.Sin(Time.time * 6f + b * 1.7f)) * 0.03f;
                            f.birds[b].localPosition = lp;
                        }
                        continue;
                    }
                }
                f.t += dt;
                if (f.t > 4f) continue;
                for (int b = 0; b < f.birds.Length; b++)
                {
                    var bird = f.birds[b];
                    bird.localPosition += f.vel[b] * dt;
                    f.vel[b].y += 1.5f * dt;
                    float flap = Mathf.Sin(Time.time * 28f + b) * 60f;
                    f.wingsL[b].localRotation = Quaternion.Euler(0, 0, 180f - flap);
                    f.wingsR[b].localRotation = Quaternion.Euler(0, 0, flap);
                }
            }
        }

        void Recycle(float playerZ)
        {
            float limit = playerZ - KeepBehind;
            while (Roofs.Count > 0 && Roofs[0].z1 < limit)
            {
                var r = Roofs[0];
                Roofs.RemoveAt(0);
                if (r.view != null) { r.view.localScale = Vector3.one; r.pool.Release(r.view); }
                r.view = null;
                _roofFree.Push(r);
            }
            for (int i = Obstacles.Count - 1; i >= 0; i--)
            {
                var o = Obstacles[i];
                if (o.z1 < limit)
                {
                    o.pool.Release(o.view);
                    o.view.rotation = Quaternion.identity;
                    Obstacles.RemoveAt(i);
                    _obsFree.Push(o);
                }
            }
            for (int i = Tokens.Count - 1; i >= 0; i--)
            {
                var t = Tokens[i];
                if (t.z < limit)
                {
                    t.pool.Release(t.view);
                    Tokens.RemoveAt(i);
                    _tokFree.Push(t);
                }
            }
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                var p = _props[i];
                if (p.zEnd < limit)
                {
                    p.view.localScale = Vector3.one;
                    p.view.rotation = Quaternion.identity;
                    p.pool.Release(p.view);
                    _props.RemoveAt(i);
                    _propFree.Push(p);
                }
            }
            for (int i = _flocks.Count - 1; i >= 0; i--)
            {
                var f = _flocks[i];
                if (f.z < limit)
                {
                    f.pool.Release(f.root);
                    _flocks.RemoveAt(i);
                }
            }
            for (int i = _hints.Count - 1; i >= 0; i--)
                if (_hints[i].z < limit) _hints.RemoveAt(i);
            for (int i = _walls.Count - 1; i >= 0; i--)
                if (_walls[i].z1 < limit) _walls.RemoveAt(i);
        }

        void ReleaseAll()
        {
            Recycle(float.MaxValue);
        }

        /// <summary>Floating origin: move every live object back by dz.</summary>
        public void Shift(float dz)
        {
            var d = new Vector3(0, 0, dz);
            _spawnZ -= dz;
            _windZoneEnd -= dz;
            for (int i = 0; i < Roofs.Count; i++) { var r = Roofs[i]; r.z0 -= dz; r.z1 -= dz; if (r.view) r.view.position -= d; }
            for (int i = 0; i < Obstacles.Count; i++) { var o = Obstacles[i]; o.z0 -= dz; o.z1 -= dz; o.view.position -= d; }
            for (int i = 0; i < Tokens.Count; i++) { var t = Tokens[i]; t.z -= dz; t.view.position -= d; }
            for (int i = 0; i < _props.Count; i++) { var p = _props[i]; p.zEnd -= dz; p.view.position -= d; }
            for (int i = 0; i < _flocks.Count; i++) { var f = _flocks[i]; f.z -= dz; f.root.position -= d; }
            for (int i = 0; i < _hints.Count; i++) { var h = _hints[i]; h.z -= dz; _hints[i] = h; }
            for (int i = 0; i < _walls.Count; i++) { var w = _walls[i]; w.z0 -= dz; w.z1 -= dz; _walls[i] = w; }
        }
    }

    /// <summary>Links a pooled pigeon flock root back to its data.</summary>
    public class FlockTag : MonoBehaviour
    {
        public PigeonFlock flock;
    }
}
