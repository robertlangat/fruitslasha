using System;
using UnityEngine;

namespace FruitSlasha
{
    public enum GameModeId
    {
        Classic = 0,
        Time = 1,
        Pipeline = 2,
        OneShot = 3,
    }

    /// <summary>
    /// Every tunable number in the game. An instance lives at
    /// Assets/Resources/FruitSlashaConfig.asset (created by FruitSlasha > Setup Project)
    /// so values can be tuned in the Inspector after playtesting without code changes.
    /// If the asset is missing, the defaults below are used.
    /// </summary>
    [CreateAssetMenu(fileName = "FruitSlashaConfig", menuName = "FruitSlasha/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        public const string ResourcePath = "FruitSlashaConfig";

        public SliceSettings slice = new SliceSettings();
        public ScoreSettings score = new ScoreSettings();
        public ClassicSettings classic = new ClassicSettings();
        public TimeSettings time = new TimeSettings();
        public PipelineSettings pipeline = new PipelineSettings();
        public OneShotSettings oneShot = new OneShotSettings();
        public AdSettings ads = new AdSettings();

        static GameConfig _instance;

        public static GameConfig Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = Resources.Load<GameConfig>(ResourcePath);
                    if (_instance == null) _instance = CreateInstance<GameConfig>();
                }
                return _instance;
            }
        }

        /// <summary>Lets tests inject a config.</summary>
        public static void SetInstance(GameConfig config) => _instance = config;
    }

    [Serializable]
    public sealed class SliceSettings
    {
        [Tooltip("Minimum blade speed (world units per second) for a swipe segment to cut.")]
        public float minSliceSpeed = 5f;
        [Tooltip("Extra forgiveness added to every object's hit radius (world units).")]
        public float hitPadding = 0.1f;
        [Tooltip("How long the swipe trail lingers (seconds).")]
        public float trailTime = 0.14f;
        [Tooltip("One Shot: a swipe must travel at least this far (world units) to use up the wave's swipe.")]
        public float oneShotMinSwipeDistance = 0.8f;
    }

    [Serializable]
    public sealed class ScoreSettings
    {
        public int pointsPerFruit = 10;
        [Tooltip("Fruits needed in one continuous swipe to earn a combo bonus.")]
        public int comboMinFruits = 3;
        [Tooltip("Combo bonus = fruits in the swipe x this value.")]
        public int comboBonusPerFruit = 10;
    }

    /// <summary>Linear ramp from "start" to "end" values over rampSeconds of play.</summary>
    [Serializable]
    public sealed class DifficultyCurve
    {
        public float rampSeconds = 150f;
        public float gravityStart = 9f;
        public float gravityEnd = 15f;
        public float waveIntervalStart = 2.6f;
        public float waveIntervalEnd = 1.2f;
        public int minFruitsStart = 1;
        public int maxFruitsStart = 3;
        public int minFruitsEnd = 3;
        public int maxFruitsEnd = 6;
        [Range(0f, 1f)] public float bombChanceStart = 0.1f;
        [Range(0f, 1f)] public float bombChanceEnd = 0.35f;
        public int maxBombsPerWave = 2;
        [Range(0f, 1f)] public float staggerChance = 0.5f;

        public float T(float elapsed) => rampSeconds <= 0f ? 1f : Mathf.Clamp01(elapsed / rampSeconds);
        public float Gravity(float elapsed) => Mathf.Lerp(gravityStart, gravityEnd, T(elapsed));
        public float WaveInterval(float elapsed) => Mathf.Lerp(waveIntervalStart, waveIntervalEnd, T(elapsed));
        public float BombChance(float elapsed) => Mathf.Lerp(bombChanceStart, bombChanceEnd, T(elapsed));

        public int FruitCount(float elapsed)
        {
            float t = T(elapsed);
            int lo = Mathf.RoundToInt(Mathf.Lerp(minFruitsStart, minFruitsEnd, t));
            int hi = Mathf.RoundToInt(Mathf.Lerp(maxFruitsStart, maxFruitsEnd, t));
            if (hi < lo) hi = lo;
            return Mathf.Max(1, UnityEngine.Random.Range(lo, hi + 1));
        }

        public int BombCount(float elapsed)
        {
            float c = BombChance(elapsed);
            int n = 0;
            for (int i = 0; i < maxBombsPerWave; i++)
            {
                float chance = i == 0 ? c : c * 0.35f;
                if (UnityEngine.Random.value < chance) n++;
            }
            return n;
        }
    }

    [Serializable]
    public sealed class ClassicSettings
    {
        public int startLives = 3;
        public int livesLostPerMissedFruit = 1;
        public int livesLostPerBomb = 1;
        [Tooltip("If true, any bomb hit ends the run immediately.")]
        public bool bombEndsRun = false;
        public DifficultyCurve difficulty = new DifficultyCurve();
    }

    [Serializable]
    public sealed class TimeSettings
    {
        public float durationSeconds = 60f;
        public float bombTimePenaltySeconds = 5f;
        public float warningSeconds = 10f;
        public DifficultyCurve difficulty = new DifficultyCurve
        {
            rampSeconds = 60f,
            gravityStart = 9.5f,
            gravityEnd = 14f,
            waveIntervalStart = 1.7f,
            waveIntervalEnd = 0.8f,
            minFruitsStart = 2,
            maxFruitsStart = 4,
            minFruitsEnd = 4,
            maxFruitsEnd = 7,
            bombChanceStart = 0.15f,
            bombChanceEnd = 0.35f,
            maxBombsPerWave = 2,
            staggerChance = 0.5f,
        };
    }

    [Serializable]
    public sealed class PipelineSettings
    {
        public int startLives = 3;
        [Tooltip("Lane offset from centre as a fraction of the usable half width.")]
        [Range(0.3f, 0.9f)] public float laneSpacing = 0.62f;
        [Tooltip("Apex height as a fraction of screen height.")]
        [Range(0.3f, 0.9f)] public float apexHeight = 0.68f;
        public int wavesToMaxSpeed = 8;
        public float launchIntervalStart = 0.85f;
        public float launchIntervalEnd = 0.32f;
        public float gravityStart = 10f;
        public float gravityEnd = 17f;
        public int waveLengthStart = 6;
        public int waveLengthEnd = 16;
        public float pauseBetweenWaves = 1.2f;
        [Range(0f, 1f)] public float bombChanceStart = 0.05f;
        [Range(0f, 1f)] public float bombChanceEnd = 0.2f;
        [Tooltip("Every N uninterrupted slices raises the score multiplier.")]
        public int streakStep = 5;
        public float multiplierPerStep = 0.5f;
        public float maxMultiplier = 4f;
    }

    [Serializable]
    public sealed class AdSettings
    {
        [Tooltip("Show a bottom banner on menus, pause and results (never during play).")]
        public bool bannersEnabled = true;
        public bool interstitialsEnabled = true;
        [Tooltip("An interstitial may show after every N finished runs, when leaving the results screen.")]
        public int interstitialEveryRuns = 2;
        [Tooltip("Minimum seconds between two interstitials.")]
        public float minSecondsBetweenInterstitials = 90f;
        [Tooltip("Privacy policy page opened from Settings.")]
        public string privacyPolicyUrl = "https://github.com/robertlangat/fruitslasha/blob/feature/fruitslasha-game/PRIVACY.md";
    }

    [Serializable]
    public sealed class OneShotSettings
    {
        public int fruitsStart = 3;
        public int fruitsMax = 6;
        [Tooltip("Add one fruit every N waves.")]
        public int wavesPerExtraFruit = 2;
        public float gravity = 8f;
        public float gravityGrowthPerWave = 0.04f;
        public float gravityMax = 13f;
        public float fruitSpacing = 1.25f;
        public float maxTiltDegrees = 28f;
        public float maxCurve = 0.45f;
        [Range(0.3f, 0.8f)] public float centerHeightMin = 0.5f;
        [Range(0.3f, 0.8f)] public float centerHeightMax = 0.64f;
        public int bombsFromWave = 3;
        [Range(0f, 1f)] public float bombChance = 0.5f;
        [Tooltip("Distance of a decoy bomb from the fruit line (world units).")]
        public float bombOffset = 1.9f;
        public int waveClearBonusPerFruit = 20;
        public float delayBetweenWaves = 1.1f;
    }
}
