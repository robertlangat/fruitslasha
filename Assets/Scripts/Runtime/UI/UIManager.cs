using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitSlasha
{
    /// <summary>
    /// Builds and drives every screen: home, mode select, high scores, how to play, settings,
    /// the in-game HUD, pause menu, results, banners, score popups and the bomb flash.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        enum Page { None, Home, Modes, Scores, HowTo, Settings }

        GameManager _gm;
        VisualLibrary _lib;
        RectTransform _canvasRect;
        RectTransform _safe;
        Image _menuBackground;

        GameObject _home, _modes, _scores, _howTo, _settings;
        Page _page = Page.None;

        // Mode select / high score dynamic texts
        readonly Dictionary<GameModeId, Text> _modeBestTexts = new Dictionary<GameModeId, Text>();
        readonly Dictionary<GameModeId, Text> _scoreRows = new Dictionary<GameModeId, Text>();

        // Settings
        Text _musicLabel, _sfxLabel, _vibLabel, _resetLabel, _tutorialLabel;
        GameObject _privacyChoices;
        bool _resetArmed;

        // HUD
        GameObject _hud;
        Text _scoreText, _bestText, _timerText, _statusText;
        GameObject _livesRow;
        readonly List<Image> _lifeDots = new List<Image>();
        GameObject _pauseButton, _skipButton;
        int _lastScore = -1;
        float _scorePunch;

        // Overlays
        GameObject _pause, _results;
        Text _resTitle, _resReason, _resMode, _resScore, _resNewBest, _resStats;

        // Banner, popups, flash
        Text _banner;
        float _bannerTime, _bannerDuration;
        RectTransform _popupLayer;
        readonly List<Text> _popupFree = new List<Text>();
        readonly List<Text> _popupActive = new List<Text>();
        readonly List<float> _popupAge = new List<float>();
        readonly List<float> _popupScale = new List<float>();
        Image _flash;
        float _flashAlpha;

        public void Init(GameManager gm, VisualLibrary lib)
        {
            _gm = gm;
            _lib = lib;
            UIKit.Init(lib);

            var canvasGo = new GameObject("Canvas", typeof(RectTransform));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRect = (RectTransform)canvasGo.transform;

            // Full-bleed menu background (ignores safe area on purpose).
            _menuBackground = UIKit.MakeImage(_canvasRect, "MenuBackground", lib.MenuBackground, Color.white);
            UIKit.Stretch(_menuBackground.rectTransform);
            var fitter = _menuBackground.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 0.5f;

            _safe = UIKit.NewRect("SafeArea", _canvasRect);
            UIKit.Stretch(_safe);
            _safe.gameObject.AddComponent<SafeAreaFitter>();

            BuildHud();
            _home = BuildHome();
            _modes = BuildModes();
            _scores = BuildScores();
            _howTo = BuildHowTo();
            _settings = BuildSettings();

            _popupLayer = UIKit.NewRect("Popups", _canvasRect);
            UIKit.Stretch(_popupLayer);

            _banner = UIKit.MakeText(_safe, "", 76, Palette.Cream, TextAnchor.MiddleCenter, true, true);
            UIKit.Anchor(_banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 330f), new Vector2(1000f, 300f));
            _banner.lineSpacing = 0.9f;
            _banner.gameObject.SetActive(false);

            _pause = BuildPause();
            _results = BuildResults();

            _flash = UIKit.MakeImage(_canvasRect, "Flash", UIKit.White, new Color(1f, 1f, 1f, 0f));
            UIKit.Stretch(_flash.rectTransform);
            _flash.gameObject.SetActive(false);

            for (int i = 0; i < 24; i++)
            {
                var t = UIKit.MakeText(_popupLayer, "", 56, Color.white, TextAnchor.MiddleCenter, true, true);
                t.rectTransform.sizeDelta = new Vector2(900f, 140f);
                t.gameObject.SetActive(false);
                _popupFree.Add(t);
            }
        }

        // ================================================================== pages

        GameObject NewPage(string name)
        {
            var rt = UIKit.NewRect(name, _safe);
            UIKit.Stretch(rt);
            UIKit.VStack(rt, 26f, new RectOffset(70, 70, 60, 60));
            rt.gameObject.SetActive(false);
            return rt.gameObject;
        }

        Text Title(Transform parent, string text, Color color)
        {
            var t = UIKit.MakeText(parent, text, 86, color, TextAnchor.MiddleCenter, true, true);
            UIKit.Size(t, 140f);
            return t;
        }

        GameObject BuildHome()
        {
            var page = NewPage("Home");
            var logo = UIKit.MakeImage(page.transform, "Logo", _lib.Logo, Color.white);
            logo.preserveAspect = true;
            UIKit.Size(logo, 470f);
            UIKit.Spacer(page.transform, 20f, 1f);
            UIKit.MakeButton(page.transform, "PLAY", Palette.Lime, Palette.Ink, () => ShowPage(Page.Modes), 78, 200f);
            UIKit.MakeButton(page.transform, "HIGH SCORES", Palette.Cream, Palette.Ink, () => ShowPage(Page.Scores));
            UIKit.MakeButton(page.transform, "HOW TO PLAY", Palette.Cream, Palette.Ink, () => ShowPage(Page.HowTo));
            UIKit.MakeButton(page.transform, "SETTINGS", Palette.Cream, Palette.Ink, () => ShowPage(Page.Settings));
            UIKit.Spacer(page.transform, 10f, 0.6f);
            var foot = UIKit.MakeText(page.transform, "Free  •  Plays offline  •  No account needed", 32, new Color(1f, 1f, 1f, 0.7f));
            UIKit.Size(foot, 60f);
            return page;
        }

        GameObject BuildModes()
        {
            var page = NewPage("ModeSelect");
            Title(page.transform, "CHOOSE A MODE", Palette.Cream);
            foreach (var id in ModeInfo.All)
            {
                var mode = id;
                var btn = UIKit.MakeButton(page.transform, "", new Color(0.07f, 0.2f, 0.26f, 0.92f), Palette.Cream, () => _gm.Play(mode), 54, 250f);
                var accent = UIKit.MakeImage(btn.transform, "Accent", UIKit.Round, ModeInfo.Accent(id), true);
                UIKit.Anchor(accent.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(26f, 190f));
                var name = UIKit.MakeText(btn.transform, ModeInfo.Name(id).ToUpperInvariant(), 60, ModeInfo.Accent(id), TextAnchor.UpperLeft, true, true);
                UIKit.Stretch(name.rectTransform, 70f, 110f, 30f, 28f);
                var tag = UIKit.MakeText(btn.transform, ModeInfo.Tagline(id), 32, Palette.Cream, TextAnchor.UpperLeft);
                UIKit.Stretch(tag.rectTransform, 70f, 20f, 30f, 120f);
                var best = UIKit.MakeText(btn.transform, "", 32, Palette.Gold, TextAnchor.UpperRight);
                UIKit.Stretch(best.rectTransform, 300f, 110f, 34f, 40f);
                _modeBestTexts[id] = best;
            }
            UIKit.Spacer(page.transform, 0f, 1f);
            UIKit.MakeButton(page.transform, "BACK", Palette.Cream, Palette.Ink, () => ShowPage(Page.Home), 50, 130f);
            return page;
        }

        GameObject BuildScores()
        {
            var page = NewPage("HighScores");
            Title(page.transform, "HIGH SCORES", Palette.Gold);
            foreach (var id in ModeInfo.All)
            {
                var card = UIKit.MakeImage(page.transform, "Row", UIKit.Round, new Color(0.07f, 0.2f, 0.26f, 0.92f), true);
                UIKit.Size(card, 190f);
                var name = UIKit.MakeText(card.transform, ModeInfo.Name(id).ToUpperInvariant(), 54, ModeInfo.Accent(id), TextAnchor.MiddleLeft, true, true);
                UIKit.Stretch(name.rectTransform, 50f, 0f, 400f, 0f);
                var val = UIKit.MakeText(card.transform, "", 34, Palette.Cream, TextAnchor.MiddleRight);
                UIKit.Stretch(val.rectTransform, 420f, 0f, 50f, 0f);
                _scoreRows[id] = val;
            }
            UIKit.Spacer(page.transform, 0f, 1f);
            UIKit.MakeButton(page.transform, "BACK", Palette.Cream, Palette.Ink, () => ShowPage(Page.Home), 50, 130f);
            return page;
        }

        GameObject BuildHowTo()
        {
            var page = NewPage("HowToPlay");
            Title(page.transform, "HOW TO PLAY", Palette.Lime);
            var content = UIKit.MakeScroll(page.transform, out _);
            var c = GameConfig.Instance;
            Section(content, "SWIPE TO SLICE", Palette.Lime,
                "Drag your finger across flying fruit. Every fruit is worth " + c.score.pointsPerFruit +
                " points. Fast swipes count along their whole path, so a quick flick still cuts everything it crosses.");
            Section(content, "AVOID BOMBS", Palette.Danger,
                "Bombs are black, spiky, ringed in red and hiss as they fly. Slicing one triggers that mode's penalty.");
            Section(content, "COMBOS", Palette.Gold,
                $"Slice {c.score.comboMinFruits} or more fruits in one continuous swipe (without lifting your finger) for a bonus of " +
                $"{c.score.comboBonusPerFruit} points per fruit.");
            Section(content, "CLASSIC", ModeInfo.Accent(GameModeId.Classic),
                $"Start with {c.classic.startLives} lives. Each fruit that falls unsliced and each bomb you hit costs a life. Waves get faster and denser.");
            Section(content, "TIME", ModeInfo.Accent(GameModeId.Time),
                $"Score as much as you can in {c.time.durationSeconds:0} seconds. Missed fruit costs nothing; a bomb burns {c.time.bombTimePenaltySeconds:0} seconds.");
            Section(content, "PIPELINE", ModeInfo.Accent(GameModeId.Pipeline),
                $"Fruit shoots up the left, centre and right lanes in faster and faster waves. Every {c.pipeline.streakStep} slices in a row raises your multiplier. " +
                $"A miss or a bomb costs one of {c.pipeline.startLives} lives and resets the streak.");
            Section(content, "ONE SHOT", ModeInfo.Accent(GameModeId.OneShot),
                "You get one swipe per wave. The fruit lines up so a well-timed swipe can reach every piece. Slice them all to clear the wave. Miss one or hit a bomb and the run ends.");
            UIKit.MakeButton(page.transform, "PLAY TUTORIAL", Palette.Lime, Palette.Ink, () => _gm.StartTutorial(null), 50, 140f);
            UIKit.MakeButton(page.transform, "BACK", Palette.Cream, Palette.Ink, () => ShowPage(Page.Home), 50, 130f);
            return page;
        }

        void Section(Transform parent, string heading, Color color, string body)
        {
            var h = UIKit.MakeText(parent, heading, 50, color, TextAnchor.LowerLeft, true, true);
            UIKit.Size(h, 80f);
            var b = UIKit.MakeText(parent, body, 36, Palette.Cream, TextAnchor.UpperLeft);
            b.lineSpacing = 1.1f;
        }

        GameObject BuildSettings()
        {
            var page = NewPage("Settings");
            Title(page.transform, "SETTINGS", Palette.Cream);
            _musicLabel = ToggleRow(page.transform, () => { SaveData.MusicOn = !SaveData.MusicOn; AudioManager.Instance.RefreshMusic(); RefreshSettings(); });
            _sfxLabel = ToggleRow(page.transform, () => { SaveData.SfxOn = !SaveData.SfxOn; RefreshSettings(); });
            _vibLabel = ToggleRow(page.transform, () =>
            {
                SaveData.VibrationOn = !SaveData.VibrationOn;
                RefreshSettings();
                Haptics.Play(HapticKind.Medium);
            });
            UIKit.Spacer(page.transform, 20f, 0f);
            var tut = UIKit.MakeButton(page.transform, "", new Color(0.07f, 0.2f, 0.26f, 0.92f), Palette.Cream, () =>
            {
                SaveData.TutorialDone = false;
                RefreshSettings();
            }, 44, 140f);
            _tutorialLabel = UIKit.MakeText(tut.transform, "", 42, Palette.Cream, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(_tutorialLabel.rectTransform);
            var reset = UIKit.MakeButton(page.transform, "", new Color(0.4f, 0.08f, 0.12f, 0.92f), Palette.Cream, () =>
            {
                if (!_resetArmed)
                {
                    _resetArmed = true;
                }
                else
                {
                    SaveData.ResetScores();
                    _resetArmed = false;
                    _resetLabel.text = "SCORES RESET";
                    return;
                }
                RefreshSettings();
            }, 44, 140f);
            _resetLabel = UIKit.MakeText(reset.transform, "", 42, Palette.Cream, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(_resetLabel.rectTransform);
            var privacyRow = UIKit.NewRect("PrivacyRow", page.transform);
            UIKit.HStack(privacyRow, 24f);
            UIKit.Size(privacyRow, 120f);
            UIKit.MakeButton(privacyRow, "PRIVACY POLICY", new Color(0.07f, 0.2f, 0.26f, 0.92f), Palette.Cream,
                () => Application.OpenURL(GameConfig.Instance.ads.privacyPolicyUrl), 36, 120f);
            _privacyChoices = UIKit.MakeButton(privacyRow, "AD PRIVACY CHOICES", new Color(0.07f, 0.2f, 0.26f, 0.92f), Palette.Cream,
                () => { if (AdsManager.Instance != null) AdsManager.Instance.ShowPrivacyOptions(); }, 36, 120f).gameObject;
            UIKit.Spacer(page.transform, 0f, 1f);
            var ver = UIKit.MakeText(page.transform,
                "FruitSlasha v" + Application.version + "  •  Free with ads\nOriginal art, models and sound. Fonts: Archivo Black & Montserrat (SIL OFL 1.1).",
                28, new Color(1f, 1f, 1f, 0.65f));
            UIKit.Size(ver, 110f);
            UIKit.MakeButton(page.transform, "BACK", Palette.Cream, Palette.Ink, () => ShowPage(Page.Home), 50, 130f);
            return page;
        }

        Text ToggleRow(Transform parent, System.Action onClick)
        {
            var btn = UIKit.MakeButton(parent, "", new Color(0.07f, 0.2f, 0.26f, 0.92f), Palette.Cream, onClick, 48, 150f);
            var label = UIKit.MakeText(btn.transform, "", 48, Palette.Cream, TextAnchor.MiddleCenter, true);
            UIKit.Stretch(label.rectTransform);
            return label;
        }

        void RefreshSettings()
        {
            _musicLabel.text = "MUSIC: " + (SaveData.MusicOn ? "ON" : "OFF");
            _sfxLabel.text = "SOUND EFFECTS: " + (SaveData.SfxOn ? "ON" : "OFF");
            _vibLabel.text = "VIBRATION: " + (SaveData.VibrationOn ? "ON" : "OFF");
            _musicLabel.color = SaveData.MusicOn ? Palette.Lime : new Color(1f, 1f, 1f, 0.5f);
            _sfxLabel.color = SaveData.SfxOn ? Palette.Lime : new Color(1f, 1f, 1f, 0.5f);
            _vibLabel.color = SaveData.VibrationOn ? Palette.Lime : new Color(1f, 1f, 1f, 0.5f);
            _tutorialLabel.text = SaveData.TutorialDone ? "REPLAY TUTORIAL NEXT GAME" : "TUTORIAL WILL PLAY NEXT GAME";
            _resetLabel.text = _resetArmed ? "TAP AGAIN TO CONFIRM" : "RESET HIGH SCORES";
            _privacyChoices.SetActive(AdsManager.Instance != null && AdsManager.Instance.PrivacyOptionsRequired);
        }

        void RefreshScores()
        {
            foreach (var id in ModeInfo.All)
            {
                int best = SaveData.BestScore(id);
                int combo = SaveData.BestCombo(id);
                if (_modeBestTexts.TryGetValue(id, out var t)) t.text = best > 0 ? "BEST " + best : "";
                if (_scoreRows.TryGetValue(id, out var r))
                    r.text = best > 0 ? $"BEST {best}\nTOP COMBO {(combo > 0 ? "x" + combo : "-")}" : "NO SCORE YET";
            }
        }

        void ShowPage(Page page)
        {
            _page = page;
            _resetArmed = false;
            _home.SetActive(page == Page.Home);
            _modes.SetActive(page == Page.Modes);
            _scores.SetActive(page == Page.Scores);
            _howTo.SetActive(page == Page.HowTo);
            _settings.SetActive(page == Page.Settings);
            if (page == Page.Modes || page == Page.Scores) RefreshScores();
            if (page == Page.Settings) RefreshSettings();
        }

        public void ShowHome()
        {
            _menuBackground.gameObject.SetActive(true);
            _hud.SetActive(false);
            _pause.SetActive(false);
            _results.SetActive(false);
            _banner.gameObject.SetActive(false);
            ShowPage(Page.Home);
        }

        public void ShowModeSelect()
        {
            ShowHome();
            ShowPage(Page.Modes);
        }

        /// <summary>Android back button / Escape.</summary>
        public void Back()
        {
            if (_page != Page.Home && _page != Page.None) ShowPage(Page.Home);
        }

        // ================================================================== HUD

        void BuildHud()
        {
            var rt = UIKit.NewRect("HUD", _safe);
            UIKit.Stretch(rt);
            _hud = rt.gameObject;

            _scoreText = UIKit.MakeText(rt, "0", 92, Palette.Cream, TextAnchor.UpperLeft, true, true);
            UIKit.Anchor(_scoreText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(560f, 120f));
            _bestText = UIKit.MakeText(rt, "", 34, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft, false, true);
            UIKit.Anchor(_bestText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, -140f), new Vector2(560f, 60f));

            var lives = UIKit.NewRect("Lives", rt);
            UIKit.Anchor(lives, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(400f, 70f));
            var h = lives.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            for (int i = 0; i < 6; i++)
            {
                var dot = UIKit.MakeImage(lives, "Life", _lib.Circle, Palette.Lime);
                dot.rectTransform.sizeDelta = new Vector2(64f, 64f);
                var ol = dot.gameObject.AddComponent<Outline>();
                ol.effectColor = Palette.Ink;
                ol.effectDistance = new Vector2(3f, -3f);
                _lifeDots.Add(dot);
            }
            _livesRow = lives.gameObject;

            _timerText = UIKit.MakeText(rt, "", 96, Palette.Cream, TextAnchor.UpperCenter, true, true);
            UIKit.Anchor(_timerText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(420f, 120f));

            _statusText = UIKit.MakeText(rt, "", 34, Palette.Gold, TextAnchor.UpperCenter, false, true);
            UIKit.Anchor(_statusText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(900f, 60f));

            var pause = UIKit.MakeButton(rt, "II", new Color(1f, 0.957f, 0.878f, 0.9f), Palette.Ink, () => _gm.Pause(), 56, 130f);
            UIKit.Anchor((RectTransform)pause.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -30f), new Vector2(130f, 130f));
            _pauseButton = pause.gameObject;

            var skip = UIKit.MakeButton(rt, "SKIP TUTORIAL", new Color(1f, 0.957f, 0.878f, 0.9f), Palette.Ink, () => _gm.SkipTutorial(), 40, 110f);
            UIKit.Anchor((RectTransform)skip.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(480f, 110f));
            _skipButton = skip.gameObject;

            _hud.SetActive(false);
        }

        public void ShowHud(GameModeBase mode)
        {
            _menuBackground.gameObject.SetActive(false);
            _home.SetActive(false);
            _modes.SetActive(false);
            _scores.SetActive(false);
            _howTo.SetActive(false);
            _settings.SetActive(false);
            _page = Page.None;
            _pause.SetActive(false);
            _results.SetActive(false);
            _hud.SetActive(true);
            _banner.gameObject.SetActive(false);
            _lastScore = -1;

            bool tutorial = mode.IsTutorial;
            _scoreText.gameObject.SetActive(!tutorial);
            _bestText.gameObject.SetActive(!tutorial && mode.SavesScores);
            _bestText.text = "BEST " + SaveData.BestScore(mode.Id);
            _skipButton.SetActive(tutorial);
            _pauseButton.SetActive(true);
            _livesRow.SetActive(mode.MaxLives > 0);
            for (int i = 0; i < _lifeDots.Count; i++) _lifeDots[i].gameObject.SetActive(i < mode.MaxLives);
            _timerText.gameObject.SetActive(mode.TimeRemaining >= 0f);
            RefreshHud(mode);
        }

        void RefreshHud(GameModeBase mode)
        {
            if (mode.Score.Score != _lastScore)
            {
                if (_lastScore >= 0) _scorePunch = 1f;
                _lastScore = mode.Score.Score;
                _scoreText.text = _lastScore.ToString();
            }
            if (mode.MaxLives > 0)
            {
                for (int i = 0; i < mode.MaxLives && i < _lifeDots.Count; i++)
                    _lifeDots[i].color = i < mode.Lives ? Palette.Lime : new Color(1f, 0.25f, 0.2f, 0.35f);
            }
            float tr = mode.TimeRemaining;
            if (tr >= 0f)
            {
                int secs = Mathf.CeilToInt(tr);
                _timerText.text = $"{secs / 60}:{secs % 60:00}";
                _timerText.color = tr <= GameConfig.Instance.time.warningSeconds ? Palette.Danger : Palette.Cream;
            }
            _statusText.text = mode.StatusText;
        }

        // ================================================================== pause & results

        GameObject Overlay(string name, out RectTransform panel, float panelHeight)
        {
            var root = UIKit.MakeImage(_canvasRect, name, UIKit.White, new Color(0.02f, 0.02f, 0.06f, 0.72f), false, true);
            UIKit.Stretch(root.rectTransform);
            var safe = UIKit.NewRect("Safe", root.transform);
            UIKit.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();
            var p = UIKit.MakeImage(safe, "Panel", UIKit.Round, new Color(0.06f, 0.18f, 0.24f, 0.97f), true);
            UIKit.Anchor(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920f, panelHeight));
            UIKit.VStack(p.rectTransform, 22f, new RectOffset(60, 60, 50, 50));
            panel = p.rectTransform;
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        GameObject BuildPause()
        {
            var go = Overlay("Pause", out var panel, 860f);
            Title(panel, "PAUSED", Palette.Cream);
            UIKit.Spacer(panel, 10f, 1f);
            UIKit.MakeButton(panel, "RESUME", Palette.Lime, Palette.Ink, () => _gm.Resume(), 64, 180f);
            UIKit.MakeButton(panel, "RESTART", Palette.Cream, Palette.Ink, () => _gm.Retry());
            UIKit.MakeButton(panel, "HOME", Palette.Cream, Palette.Ink, () => _gm.GoHome());
            return go;
        }

        public void ShowPause(bool on)
        {
            _pause.SetActive(on);
        }

        GameObject BuildResults()
        {
            var go = Overlay("Results", out var panel, 1420f);
            _resTitle = UIKit.MakeText(panel, "GAME OVER", 88, Palette.Danger, TextAnchor.MiddleCenter, true, true);
            UIKit.Size(_resTitle, 120f);
            _resReason = UIKit.MakeText(panel, "", 34, new Color(1f, 1f, 1f, 0.8f));
            UIKit.Size(_resReason, 50f);
            _resMode = UIKit.MakeText(panel, "", 38, Palette.Lime, TextAnchor.MiddleCenter, true);
            UIKit.Size(_resMode, 60f);
            var label = UIKit.MakeText(panel, "SCORE", 36, Palette.Cream);
            UIKit.Size(label, 50f);
            _resScore = UIKit.MakeText(panel, "0", 150, Palette.Gold, TextAnchor.MiddleCenter, true, true);
            UIKit.Size(_resScore, 180f);
            _resNewBest = UIKit.MakeText(panel, "NEW PERSONAL BEST!", 50, Palette.Lime, TextAnchor.MiddleCenter, true, true);
            UIKit.Size(_resNewBest, 70f);
            _resStats = UIKit.MakeText(panel, "", 38, Palette.Cream);
            _resStats.lineSpacing = 1.15f;
            UIKit.Size(_resStats, 210f);
            UIKit.Spacer(panel, 0f, 1f);
            UIKit.MakeButton(panel, "RETRY", Palette.Lime, Palette.Ink, () => _gm.Retry(), 72, 190f);
            var row = UIKit.NewRect("Row", panel);
            UIKit.HStack(row, 24f);
            UIKit.Size(row, 140f);
            UIKit.MakeButton(row, "MODES", Palette.Cream, Palette.Ink, () => _gm.GoToModeSelect(), 46, 140f);
            UIKit.MakeButton(row, "HOME", Palette.Cream, Palette.Ink, () => _gm.GoHome(), 46, 140f);
            return go;
        }

        public void ShowResults(GameModeBase mode, bool newBest, int personalBest)
        {
            _hud.SetActive(false);
            _pause.SetActive(false);
            _banner.gameObject.SetActive(false);
            _resTitle.text = mode.OverTitle;
            _resTitle.color = mode.OverTitle == "TIME'S UP" ? Palette.Gold : Palette.Danger;
            _resReason.text = mode.OverReason;
            _resMode.text = mode.DisplayName.ToUpperInvariant() + " MODE";
            _resMode.color = ModeInfo.Accent(mode.Id);
            _resScore.text = mode.Score.Score.ToString();
            _resNewBest.gameObject.SetActive(newBest);
            var s = mode.Score;
            string stats = $"Best combo   {(s.BestCombo > 0 ? "x" + s.BestCombo : "-")}\n" +
                           $"Personal best   {personalBest}\n" +
                           $"Fruit sliced   {s.FruitsSliced}";
            if (mode.Id == GameModeId.Pipeline) stats += $"\nLongest streak   {s.BestStreak}";
            if (mode.Id == GameModeId.OneShot) stats += $"\nWaves cleared   {s.WavesCleared}";
            _resStats.text = stats;
            _results.SetActive(true);
        }

        // ================================================================== banner, popups, flash

        public void Banner(string text, Color color, float seconds)
        {
            _banner.text = text;
            _banner.color = color;
            _bannerDuration = Mathf.Max(0.2f, seconds);
            _bannerTime = 0f;
            _banner.gameObject.SetActive(true);
        }

        public void Popup(Vector3 screenPos, string text, Color color, float scale)
        {
            Text t;
            if (_popupFree.Count > 0)
            {
                t = _popupFree[_popupFree.Count - 1];
                _popupFree.RemoveAt(_popupFree.Count - 1);
            }
            else
            {
                t = _popupActive[0];
                _popupActive.RemoveAt(0);
                _popupAge.RemoveAt(0);
                _popupScale.RemoveAt(0);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_popupLayer, screenPos, null, out var local);
            t.rectTransform.anchoredPosition = local;
            t.text = text;
            t.color = color;
            t.gameObject.SetActive(true);
            t.transform.SetAsLastSibling();
            _popupActive.Add(t);
            _popupAge.Add(0f);
            _popupScale.Add(scale);
        }

        public void ClearPopups()
        {
            for (int i = 0; i < _popupActive.Count; i++)
            {
                _popupActive[i].gameObject.SetActive(false);
                _popupFree.Add(_popupActive[i]);
            }
            _popupActive.Clear();
            _popupAge.Clear();
            _popupScale.Clear();
            _banner.gameObject.SetActive(false);
        }

        public void Flash(Color color)
        {
            _flashAlpha = color.a;
            color.a = _flashAlpha;
            _flash.color = color;
            _flash.gameObject.SetActive(true);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float udt = Time.unscaledDeltaTime;

            var mode = _gm != null && _gm.Arena != null ? _gm.Arena.Mode : null;
            if (_hud.activeSelf && mode != null) RefreshHud(mode);

            if (_scorePunch > 0f)
            {
                _scorePunch = Mathf.Max(0f, _scorePunch - udt * 5f);
                float s = 1f + 0.18f * _scorePunch;
                _scoreText.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            if (_banner.gameObject.activeSelf && dt > 0f)
            {
                _bannerTime += dt;
                float t = _bannerTime / _bannerDuration;
                if (t >= 1f) _banner.gameObject.SetActive(false);
                else
                {
                    var c = _banner.color;
                    c.a = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
                    _banner.color = c;
                    float pop = Mathf.Clamp01(_bannerTime / 0.15f);
                    float sc = Mathf.Lerp(1.25f, 1f, pop);
                    _banner.rectTransform.localScale = new Vector3(sc, sc, 1f);
                }
            }

            if (dt > 0f)
            {
                for (int i = _popupActive.Count - 1; i >= 0; i--)
                {
                    _popupAge[i] += dt;
                    float age = _popupAge[i];
                    const float life = 0.85f;
                    var t = _popupActive[i];
                    if (age >= life)
                    {
                        t.gameObject.SetActive(false);
                        _popupFree.Add(t);
                        _popupActive.RemoveAt(i);
                        _popupAge.RemoveAt(i);
                        _popupScale.RemoveAt(i);
                        continue;
                    }
                    float k = age / life;
                    var rt = t.rectTransform;
                    rt.anchoredPosition += new Vector2(0f, 150f * dt);
                    float punch = age < 0.12f ? Mathf.Lerp(1.5f, 1f, age / 0.12f) : 1f;
                    float sc = _popupScale[i] * punch;
                    rt.localScale = new Vector3(sc, sc, 1f);
                    var c = t.color;
                    c.a = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
                    t.color = c;
                }
            }

            if (_flash.gameObject.activeSelf)
            {
                _flashAlpha -= udt * 2.6f;
                if (_flashAlpha <= 0f) _flash.gameObject.SetActive(false);
                else
                {
                    var c = _flash.color;
                    c.a = _flashAlpha;
                    _flash.color = c;
                }
            }
        }
    }
}
