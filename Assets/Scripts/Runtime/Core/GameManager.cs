using UnityEngine;
using UnityEngine.EventSystems;

namespace FruitSlasha
{
    /// <summary>
    /// Creates the whole game at startup (camera, light, managers, UI) and owns the app flow:
    /// menus → (first-run tutorial) → play → pause → results.
    /// The scene itself can be empty; <see cref="Boot"/> runs automatically.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        enum State { Menu, Playing, Paused, Results }

        public static GameManager Instance { get; private set; }

        State _state = State.Menu;
        GameModeId _currentMode = GameModeId.Classic;
        bool _currentIsTutorial;
        GameModeId? _afterTutorial;

        Camera _cam;
        VisualLibrary _lib;
        Effects _fx;
        UIManager _ui;
        AudioManager _audio;
        SwipeInput _input;
        AdsManager _ads;

        public Arena Arena { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("FruitSlasha");
            DontDestroyOnLoad(go);
            go.AddComponent<GameManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadows = ShadowQuality.Disable;
            Input.multiTouchEnabled = true;
            Screen.orientation = ScreenOrientation.Portrait;

            SetupCamera();
            SetupLighting();
            SetupEventSystem();

            _lib = VisualLibrary.Build();
            _audio = gameObject.AddComponent<AudioManager>();
            _ads = gameObject.AddComponent<AdsManager>();
            _ads.BannerHeightChanged += h => SafeAreaFitter.ExtraBottomPixels = h;

            var fxGo = new GameObject("Effects");
            fxGo.transform.SetParent(transform, false);
            _fx = fxGo.AddComponent<Effects>();
            _fx.Init(_lib, _cam);
            _fx.ShowGameBackground(false);

            var uiGo = new GameObject("UI");
            uiGo.transform.SetParent(transform, false);
            _ui = uiGo.AddComponent<UIManager>();
            _ui.Init(this, _lib);

            var inputGo = new GameObject("SwipeInput");
            inputGo.transform.SetParent(transform, false);
            _input = inputGo.AddComponent<SwipeInput>();
            _input.Init(_lib.SpriteMaterial, GameConfig.Instance.slice.trailTime);

            var arenaGo = new GameObject("Arena");
            arenaGo.transform.SetParent(transform, false);
            Arena = arenaGo.AddComponent<Arena>();
            Arena.Init(_cam, _lib, _fx, _ui, _audio, _input);
            Arena.RunFinished += OnRunFinished;

            _ui.ShowHome();
            _audio.PlayMusic(false);
            _ads.SetBannerVisible(true);

            string shots = ScreenshotDirector.RequestedFolder();
            if (shots != null)
            {
                _screenshotRun = true;
                gameObject.AddComponent<ScreenshotDirector>().Begin(this, shots);
            }
        }

        bool _screenshotRun;

        void SetupCamera()
        {
            var existing = Camera.main;
            if (existing != null) existing.gameObject.SetActive(false);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(transform, false);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.08f, 0.1f, 0.16f);
            _cam.fieldOfView = 60f;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 40f;
            _cam.allowHDR = false;
            camGo.AddComponent<AudioListener>();
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l.gameObject != camGo) l.enabled = false;
        }

        static void SetupLighting()
        {
            var lightGo = new GameObject("Sun");
            lightGo.transform.rotation = Quaternion.Euler(35f, -25f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.15f;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.shadows = LightShadows.None;
            DontDestroyOnLoad(lightGo);

            var fill = new GameObject("Fill");
            fill.transform.rotation = Quaternion.Euler(-20f, 150f, 0f);
            var f = fill.AddComponent<Light>();
            f.type = LightType.Directional;
            f.intensity = 0.35f;
            f.color = new Color(0.6f, 0.75f, 1f);
            f.shadows = LightShadows.None;
            DontDestroyOnLoad(fill);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.4f, 0.46f);
            RenderSettings.fog = false;
        }

        static void SetupEventSystem()
        {
            if (EventSystem.current != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
            DontDestroyOnLoad(es);
        }

        // ------------------------------------------------------------------ flow

        /// <summary>Entry point from the mode selector. Runs the tutorial first on a fresh install.</summary>
        public void Play(GameModeId id)
        {
            if (!SaveData.TutorialDone)
            {
                StartTutorial(id);
                return;
            }
            StartMode(id);
        }

        public void StartTutorial(GameModeId? thenPlay)
        {
            _afterTutorial = thenPlay;
            _currentIsTutorial = true;
            Begin(new TutorialMode());
        }

        void StartMode(GameModeId id)
        {
            _currentMode = id;
            _currentIsTutorial = false;
            Begin(GameModeBase.Create(id));
        }

        void Begin(GameModeBase mode)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _audio.SetMusicDucked(false);
            _state = State.Playing;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _fx.ShowGameBackground(true);
            _ads.SetBannerVisible(false);
            Arena.StartRun(mode); // initialises the mode before the HUD reads it
            _ui.ShowHud(mode);
            _audio.PlayMusic(true);
        }

        void OnRunFinished(GameModeBase mode)
        {
            if (mode is TutorialMode)
            {
                SaveData.TutorialDone = true;
                var next = _afterTutorial;
                _afterTutorial = null;
                if (next.HasValue) StartMode(next.Value);
                else GoHome();
                return;
            }

            bool newBest = mode.SavesScores && SaveData.Submit(mode.Id, mode.Score.Score, mode.Score.BestCombo);
            _state = State.Results;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            _ui.ShowResults(mode, newBest, SaveData.BestScore(mode.Id));
            _audio.SetMusicDucked(true);
            _ads.NotifyRunFinished();
            _ads.SetBannerVisible(true);
        }

        public void SkipTutorial()
        {
            SaveData.TutorialDone = true;
            var next = _afterTutorial;
            _afterTutorial = null;
            if (next.HasValue) StartMode(next.Value);
            else GoHome();
        }

        public void Pause()
        {
            if (_state != State.Playing) return;
            _state = State.Paused;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            _audio.SetMusicDucked(true);
            Arena.CancelSwipe();
            _ui.ShowPause(true);
            _ads.SetBannerVisible(true);
        }

        public void Resume()
        {
            if (_state != State.Paused) return;
            _state = State.Playing;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _audio.SetMusicDucked(false);
            _ads.SetBannerVisible(false);
            _ui.ShowPause(false);
        }

        /// <summary>Leaving the results screen is the one natural break where an interstitial may appear.</summary>
        void LeaveResults(System.Action next)
        {
            if (_state == State.Results) _ads.ShowInterstitialIfDue(next);
            else next();
        }

        public void Retry() => LeaveResults(DoRetry);
        public void GoHome() => LeaveResults(DoGoHome);
        public void GoToModeSelect() => LeaveResults(DoGoToModeSelect);

        void DoRetry()
        {
            if (_currentIsTutorial) StartTutorial(_afterTutorial);
            else StartMode(_currentMode);
        }

        void DoGoHome()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            _audio.SetMusicDucked(false);
            _state = State.Menu;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Arena.StopAndClear();
            _fx.ShowGameBackground(false);
            _ui.ShowHome();
            _audio.PlayMusic(false);
            _ads.SetBannerVisible(true);
        }

        void DoGoToModeSelect()
        {
            DoGoHome();
            _ui.ShowModeSelect();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                switch (_state)
                {
                    case State.Playing: Pause(); break;
                    case State.Paused: Resume(); break;
                    case State.Results: GoHome(); break;
                    default: _ui.Back(); break;
                }
            }
        }

        // Pause automatically when the player switches apps or the screen turns off.
        void OnApplicationPause(bool paused)
        {
            if (_screenshotRun) return;
            if (paused)
            {
                Pause();
                PlayerPrefs.Save();
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused && !_screenshotRun) Pause();
        }
    }
}
