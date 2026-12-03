using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Automated store-screenshot run. Only active when the player is started with
    /// <c>-fsScreenshots &lt;folder&gt;</c>: it walks through the menus, plays each mode with
    /// scripted swipes, saves PNG screenshots and quits. Never runs in normal play.
    /// </summary>
    public sealed class ScreenshotDirector : MonoBehaviour
    {
        string _dir;
        GameManager _gm;

        public static string RequestedFolder()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-fsScreenshots") return args[i + 1];
            return null;
        }

        public void Begin(GameManager gm, string dir)
        {
            _gm = gm;
            _dir = dir;
            Directory.CreateDirectory(dir);
            SaveData.TutorialDone = true;
            StartCoroutine(Run());
        }

        Arena A => _gm.Arena;

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_dir, name + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[Screenshots] " + path);
            yield return null;
            yield return null;
        }

        List<Projectile> Targets(int max, float minY)
        {
            var list = new List<Projectile>();
            var f = A.Field;
            foreach (var p in A.Projectiles)
            {
                if (p.Done || p.Sliced || p.IsBomb || !p.Launched) continue;
                if (p.Position.y < minY || p.Position.y > f.Top - 1.2f) continue;
                if (p.Position.x < f.SafeLeft + 0.3f || p.Position.x > f.SafeRight - 0.3f) continue;
                list.Add(p);
            }
            list.Sort((a, b) => a.Position.x.CompareTo(b.Position.x));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        /// <summary>Waits until at least <paramref name="count"/> fruit are well inside the screen.</summary>
        IEnumerator WaitForFruit(int count, float timeout)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (Time.realtimeSinceStartup < end)
            {
                if (Targets(count, A.Field.Bottom + A.Field.Height * 0.3f).Count >= count) yield break;
                yield return null;
            }
        }

        /// <summary>Swipes through the given fruit; optionally takes a screenshot part-way.</summary>
        IEnumerator Swipe(List<Projectile> targets, float duration, string shotName, float shotAt)
        {
            if (targets.Count == 0) yield break;
            var pts = new List<Vector2>();
            Vector2 first = targets[0].Position, last = targets[targets.Count - 1].Position;
            Vector2 dir = targets.Count > 1 ? (last - first).normalized : new Vector2(1f, 0.3f).normalized;
            pts.Add(first - dir * 1.6f + new Vector2(0f, -0.3f));
            foreach (var t in targets) pts.Add(t.Position);
            pts.Add(last + dir * 1.6f + new Vector2(0f, 0.3f));

            var input = A.Input;
            input.InjectDown(pts[0]);
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            bool shot = shotName == null;
            while (true)
            {
                float k = Mathf.Clamp01((Time.realtimeSinceStartup - t0) / duration);
                float seg = k * (pts.Count - 1);
                int i = Mathf.Min(pts.Count - 2, Mathf.FloorToInt(seg));
                // Follow fruit as they move so the blade really crosses them.
                Vector2 a = i == 0 || i - 1 >= targets.Count ? pts[i] : targets[i - 1].Position;
                Vector2 b = i >= targets.Count ? pts[i + 1] : targets[i].Position;
                input.InjectMove(Vector2.Lerp(a, b, seg - i));
                if (!shot && k >= shotAt)
                {
                    shot = true;
                    yield return Shot(shotName);
                }
                if (k >= 1f) break;
                yield return null;
            }
            input.InjectUp();
            yield return null;
        }

        IEnumerator Run()
        {
            Time.captureFramerate = 0;
            yield return new WaitForSecondsRealtime(4f); // splash + boot

            // 1. Home
            yield return Shot("01_home");

            // 2. Mode select
            _gm.GoToModeSelect();
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot("02_modes");

            // 3. Classic: slicing mid-swipe, then a combo
            _gm.Play(GameModeId.Classic);
            yield return new WaitForSecondsRealtime(3f);
            yield return WaitForFruit(2, 12f);
            yield return Swipe(Targets(3, A.Field.Bottom + 2f), 0.35f, "03_classic_slice", 0.62f);
            yield return new WaitForSecondsRealtime(1.5f);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                yield return WaitForFruit(3, 8f);
                var t = Targets(5, A.Field.Bottom + 2f);
                if (t.Count < 3) continue;
                yield return Swipe(t, 0.3f, null, 1f);
                yield return new WaitForSecondsRealtime(0.18f);
                yield return Shot("04_combo");
                break;
            }
            // let the run end so the results screen appears
            float stop = Time.realtimeSinceStartup + 60f;
            while (A.Mode != null && !A.Mode.IsOver && Time.realtimeSinceStartup < stop) yield return null;
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Shot("08_results");

            // 4. Time mode
            _gm.GoHome();
            yield return new WaitForSecondsRealtime(0.5f);
            _gm.Play(GameModeId.Time);
            yield return new WaitForSecondsRealtime(6f);
            yield return WaitForFruit(2, 10f);
            yield return Swipe(Targets(3, A.Field.Bottom + 2f), 0.35f, "05_time_mode", 0.6f);
            yield return new WaitForSecondsRealtime(0.5f);

            // 5. Pipeline
            _gm.GoHome();
            yield return new WaitForSecondsRealtime(0.5f);
            _gm.Play(GameModeId.Pipeline);
            yield return new WaitForSecondsRealtime(2.5f);
            for (int i = 0; i < 6; i++)
            {
                yield return WaitForFruit(1, 4f);
                yield return Swipe(Targets(1, A.Field.Bottom + 3f), 0.2f, i == 5 ? "06_pipeline" : null, 0.6f);
                yield return new WaitForSecondsRealtime(0.25f);
            }

            // 6. One Shot: shoot the line of fruit at its peak
            _gm.GoHome();
            yield return new WaitForSecondsRealtime(0.5f);
            _gm.Play(GameModeId.OneShot);
            yield return new WaitForSecondsRealtime(1.5f);
            float until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until && A.Mode is OneShotMode os)
            {
                var wave = os.WaveFruit;
                bool peaked = wave.Count > 0;
                foreach (var p in wave) if (!p.Launched || p.Velocity.y > 0.6f) peaked = false;
                if (peaked) break;
                yield return null;
            }
            yield return Shot("07_one_shot_line");
            if (A.Mode is OneShotMode os2)
            {
                var all = new List<Projectile>(os2.WaveFruit);
                all.Sort((a, b) => a.Position.x.CompareTo(b.Position.x));
                yield return Swipe(all, 0.3f, "09_one_shot_slice", 0.7f);
            }
            yield return new WaitForSecondsRealtime(1f);

            Debug.Log("[Screenshots] done");
            Application.Quit();
        }
    }
}
