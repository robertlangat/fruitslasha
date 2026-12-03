using System;
using System.Collections.Generic;
using UnityEngine;
#if FS_ADMOB
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

namespace FruitSlasha
{
    /// <summary>
    /// Google AdMob integration.
    /// - Asks for consent first (Google UMP; shown only where required, e.g. EEA/UK).
    /// - Bottom banner on menus, pause and results, never during gameplay.
    /// - Interstitial at a natural break: when leaving the results screen, at most every
    ///   N runs and never more often than a minimum interval.
    /// Test APKs (FS_TEST_ADS define) and development builds always use Google's test ad units so your own ads are never
    /// clicked or viewed during testing; release builds use the real units below.
    /// </summary>
    public sealed class AdsManager : MonoBehaviour
    {
        public const string AndroidAppId = "ca-app-pub-8306955081407788~2931154664";
        const string BannerUnitId = "ca-app-pub-8306955081407788/6781488506";
        const string InterstitialUnitId = "ca-app-pub-8306955081407788/8869877055";

        // Google's public test units: https://developers.google.com/admob/android/test-ads
        const string TestBannerUnitId = "ca-app-pub-3940256099942544/9214589741";
        const string TestInterstitialUnitId = "ca-app-pub-3940256099942544/1033173712";

        public static AdsManager Instance { get; private set; }

#if FS_TEST_ADS
        public static bool UsingTestAds => true;
#else
        public static bool UsingTestAds => Debug.isDebugBuild;
#endif
        static string BannerId => UsingTestAds ? TestBannerUnitId : BannerUnitId;
        static string InterstitialId => UsingTestAds ? TestInterstitialUnitId : InterstitialUnitId;

        /// <summary>Raised with the banner height in screen pixels (0 when hidden).</summary>
        public event Action<float> BannerHeightChanged;

        readonly Queue<Action> _mainThread = new Queue<Action>();
        AdSettings _settings;
        bool _initStarted;
        bool _ready;
        bool _bannerWanted;
        float _bannerHeight;
        int _runsSinceInterstitial;
        float _lastInterstitialTime = -9999f;
        Action _afterInterstitial;
        bool _showingInterstitial;

#if FS_ADMOB
        BannerView _banner;
        bool _bannerLoaded;
        InterstitialAd _interstitial;
        bool _loadingInterstitial;
#endif

        public bool Ready => _ready;

        public bool PrivacyOptionsRequired
        {
            get
            {
#if FS_ADMOB && !UNITY_EDITOR
                return ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
#else
                return false;
#endif
            }
        }

        void Awake()
        {
            Instance = this;
            _settings = GameConfig.Instance.ads;
        }

        void Start()
        {
            GatherConsentThenInit();
        }

        void Run(Action a)
        {
            lock (_mainThread) _mainThread.Enqueue(a);
        }

        void Update()
        {
            while (true)
            {
                Action a;
                lock (_mainThread)
                {
                    if (_mainThread.Count == 0) break;
                    a = _mainThread.Dequeue();
                }
                try { a(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        // ------------------------------------------------------------------ consent + init

        void GatherConsentThenInit()
        {
#if FS_ADMOB
#if UNITY_EDITOR
            InitAds();
#else
            try
            {
                var request = new ConsentRequestParameters();
                ConsentInformation.Update(request, updateError => Run(() =>
                {
                    if (updateError != null) Debug.LogWarning("[Ads] Consent update failed: " + updateError.Message);
                    ConsentForm.LoadAndShowConsentFormIfRequired(formError => Run(() =>
                    {
                        if (formError != null) Debug.LogWarning("[Ads] Consent form: " + formError.Message);
                        if (ConsentInformation.CanRequestAds()) InitAds();
                    }));
                }));
                // Consent from a previous session lets ads start straight away.
                if (ConsentInformation.CanRequestAds()) InitAds();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Ads] Consent flow failed: " + e.Message);
            }
#endif
#endif
        }

        void InitAds()
        {
#if FS_ADMOB
            if (_initStarted) return;
            _initStarted = true;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.SetRequestConfiguration(new RequestConfiguration
            {
                MaxAdContentRating = MaxAdContentRating.PG,
            });
            MobileAds.Initialize(status => Run(() =>
            {
                _ready = true;
                if (_settings.bannersEnabled) LoadBanner();
                if (_settings.interstitialsEnabled) LoadInterstitial();
            }));
#endif
        }

        public void ShowPrivacyOptions()
        {
#if FS_ADMOB && !UNITY_EDITOR
            ConsentForm.ShowPrivacyOptionsForm(error => Run(() =>
            {
                if (error != null) Debug.LogWarning("[Ads] Privacy options: " + error.Message);
            }));
#endif
        }

        // ------------------------------------------------------------------ banner

        /// <summary>Menus, pause and results want a banner; gameplay does not.</summary>
        public void SetBannerVisible(bool visible)
        {
            _bannerWanted = visible && _settings.bannersEnabled;
            ApplyBanner();
        }

        void LoadBanner()
        {
#if FS_ADMOB
            if (_banner != null) return;
            var size = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
            _banner = new BannerView(BannerId, size, AdPosition.Bottom);
            _banner.OnBannerAdLoaded += () => Run(() =>
            {
                _bannerLoaded = true;
                ApplyBanner();
            });
            _banner.OnBannerAdLoadFailed += error => Run(() =>
            {
                Debug.LogWarning("[Ads] Banner failed: " + error.GetMessage());
                _bannerLoaded = false;
                ApplyBanner();
            });
            _banner.LoadAd(new AdRequest());
            _banner.Hide();
#endif
        }

        void ApplyBanner()
        {
            float height = 0f;
#if FS_ADMOB
            if (_banner != null)
            {
                if (_bannerWanted && _bannerLoaded && !_showingInterstitial)
                {
                    _banner.Show();
                    height = _banner.GetHeightInPixels();
                }
                else
                {
                    _banner.Hide();
                }
            }
#endif
            if (!Mathf.Approximately(height, _bannerHeight))
            {
                _bannerHeight = height;
                BannerHeightChanged?.Invoke(height);
            }
        }

        // ------------------------------------------------------------------ interstitial

        void LoadInterstitial()
        {
#if FS_ADMOB
            if (_interstitial != null || _loadingInterstitial) return;
            _loadingInterstitial = true;
            InterstitialAd.Load(InterstitialId, new AdRequest(), (ad, error) => Run(() =>
            {
                _loadingInterstitial = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning("[Ads] Interstitial failed: " + (error != null ? error.GetMessage() : "no ad"));
                    Invoke(nameof(LoadInterstitial), 30f);
                    return;
                }
                _interstitial = ad;
                ad.OnAdFullScreenContentClosed += () => Run(FinishInterstitial);
                ad.OnAdFullScreenContentFailed += e => Run(FinishInterstitial);
            }));
#endif
        }

        /// <summary>Call once when a run ends (counts toward interstitial frequency).</summary>
        public void NotifyRunFinished()
        {
            _runsSinceInterstitial++;
        }

        /// <summary>
        /// Shows an interstitial if one is due and loaded, then runs <paramref name="then"/>.
        /// If no ad is shown, <paramref name="then"/> runs immediately.
        /// </summary>
        public void ShowInterstitialIfDue(Action then)
        {
#if FS_ADMOB
            bool due = _settings.interstitialsEnabled && _ready &&
                       _runsSinceInterstitial >= Mathf.Max(1, _settings.interstitialEveryRuns) &&
                       Time.realtimeSinceStartup - _lastInterstitialTime >= _settings.minSecondsBetweenInterstitials;
            if (due && _interstitial != null && _interstitial.CanShowAd())
            {
                _afterInterstitial = then;
                _showingInterstitial = true;
                _runsSinceInterstitial = 0;
                _lastInterstitialTime = Time.realtimeSinceStartup;
                ApplyBanner();
                AudioListener.pause = true;
                _interstitial.Show();
                return;
            }
#endif
            then?.Invoke();
        }

        void FinishInterstitial()
        {
#if FS_ADMOB
            if (_interstitial != null)
            {
                _interstitial.Destroy();
                _interstitial = null;
            }
            LoadInterstitial();
#endif
            _showingInterstitial = false;
            AudioListener.pause = false;
            var next = _afterInterstitial;
            _afterInterstitial = null;
            ApplyBanner();
            next?.Invoke();
        }
    }
}
