using System.Collections.Generic;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>Personal bests (per mode) and settings, stored in PlayerPrefs so they survive app restarts.</summary>
    public static class SaveData
    {
        const string Prefix = "fs1_";

        static string BestKey(GameModeId m) => Prefix + "best_" + (int)m;
        static string ComboKey(GameModeId m) => Prefix + "combo_" + (int)m;

        public static int BestScore(GameModeId m) => PlayerPrefs.GetInt(BestKey(m), 0);
        public static int BestCombo(GameModeId m) => PlayerPrefs.GetInt(ComboKey(m), 0);

        /// <summary>Records a finished run. Returns true if the score is a new personal best.</summary>
        public static bool Submit(GameModeId m, int score, int combo)
        {
            bool newBest = score > BestScore(m);
            if (newBest) PlayerPrefs.SetInt(BestKey(m), score);
            if (combo > BestCombo(m)) PlayerPrefs.SetInt(ComboKey(m), combo);
            PlayerPrefs.Save();
            return newBest && score > 0;
        }

        public static void ResetScores()
        {
            foreach (var m in ModeInfo.All)
            {
                PlayerPrefs.DeleteKey(BestKey(m));
                PlayerPrefs.DeleteKey(ComboKey(m));
            }
            PlayerPrefs.Save();
        }

        static bool GetBool(string key, bool def) => PlayerPrefs.GetInt(Prefix + key, def ? 1 : 0) == 1;

        static void SetBool(string key, bool v)
        {
            PlayerPrefs.SetInt(Prefix + key, v ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static bool MusicOn { get => GetBool("music", true); set => SetBool("music", value); }
        public static bool SfxOn { get => GetBool("sfx", true); set => SetBool("sfx", value); }
        public static bool VibrationOn { get => GetBool("vibration", true); set => SetBool("vibration", value); }
        public static bool TutorialDone { get => GetBool("tutorial", false); set => SetBool("tutorial", value); }
    }

    public static class Haptics
    {
        public static void Play(HapticKind kind)
        {
            if (!SaveData.VibrationOn) return;
            long ms = kind == HapticKind.Heavy ? 220 : kind == HapticKind.Medium ? 60 : 25;
            Vibrate(ms);
        }

        static void Vibrate(long ms)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                {
                    if (vibrator == null) return;
                    int sdk;
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                        sdk = version.GetStatic<int>("SDK_INT");
                    if (sdk >= 26)
                    {
                        using (var effects = new AndroidJavaClass("android.os.VibrationEffect"))
                        using (var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", ms, -1))
                            vibrator.Call("vibrate", effect);
                    }
                    else
                    {
                        vibrator.Call("vibrate", ms);
                    }
                }
            }
            catch (System.Exception)
            {
                if (ms >= 100) Handheld.Vibrate();
            }
#elif UNITY_IOS && !UNITY_EDITOR
            if (ms >= 100) Handheld.Vibrate();
#endif
        }
    }

    /// <summary>Sound effects (pooled voices) and looping music.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        AudioClip[] _slices;
        AudioSource[] _voices;
        int _next;
        AudioSource _ui;
        AudioSource _music;
        AudioClip _menuMusic, _gameMusic;
        public AudioClip FuseClip { get; private set; }
        bool _gameMusicWanted;

        void Awake()
        {
            Instance = this;
            _slices = new[] { Load("slice_1"), Load("slice_2"), Load("slice_3") };
            _clips[Sfx.Swipe] = Load("swipe");
            _clips[Sfx.Combo] = Load("combo");
            _clips[Sfx.BombLaunch] = Load("bomb_launch");
            _clips[Sfx.BombExplode] = Load("bomb_explode");
            _clips[Sfx.Launch] = Load("launch");
            _clips[Sfx.Miss] = Load("miss");
            _clips[Sfx.GameOver] = Load("gameover");
            _clips[Sfx.Click] = Load("click");
            _clips[Sfx.Tick] = Load("tick");
            _clips[Sfx.WaveClear] = Load("wave_clear");
            _clips[Sfx.Start] = Load("start");
            _clips[Sfx.LifeLost] = Load("life_lost");
            FuseClip = Load("bomb_fuse");
            _menuMusic = Load("music_menu");
            _gameMusic = Load("music_game");

            _voices = new AudioSource[12];
            for (int i = 0; i < _voices.Length; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                _voices[i] = s;
            }
            _ui = gameObject.AddComponent<AudioSource>();
            _ui.playOnAwake = false;
            _ui.ignoreListenerPause = true;
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;
            _music.volume = 0.42f;
            _music.ignoreListenerPause = true;
        }

        static AudioClip Load(string name)
        {
            var clip = Resources.Load<AudioClip>("Audio/" + name);
            if (clip == null) Debug.LogWarning("[FruitSlasha] Missing audio clip " + name);
            return clip;
        }

        public void Play(Sfx sfx, float volume = 1f, float pitch = 1f)
        {
            if (!SaveData.SfxOn) return;
            if (sfx == Sfx.Slice)
            {
                PlayClip(_slices[Random.Range(0, _slices.Length)], volume, pitch);
                return;
            }
            if (!_clips.TryGetValue(sfx, out var clip) || clip == null) return;
            if (sfx == Sfx.Click)
            {
                _ui.PlayOneShot(clip, volume * 0.8f);
                return;
            }
            PlayClip(clip, volume, pitch);
        }

        void PlayClip(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            var src = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            src.Stop();
            src.clip = clip;
            src.volume = volume;
            src.pitch = pitch;
            src.Play();
        }

        public void PlayMusic(bool game)
        {
            _gameMusicWanted = game;
            RefreshMusic();
        }

        public void RefreshMusic()
        {
            if (!SaveData.MusicOn)
            {
                _music.Stop();
                return;
            }
            var clip = _gameMusicWanted ? _gameMusic : _menuMusic;
            if (clip == null) return;
            if (_music.clip == clip && _music.isPlaying) return;
            _music.clip = clip;
            _music.Play();
        }

        public void SetMusicDucked(bool ducked)
        {
            _music.volume = ducked ? 0.18f : 0.42f;
        }
    }
}
