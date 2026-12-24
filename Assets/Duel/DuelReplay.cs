#if CLOUD_DUEL_REPLAY
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CloudDuel
{
    // Dedicated verification player. Samples enter through the same 21-point hand
    // projection, gesture filter and phase controller as the webcam.
    internal static class DuelReplay
    {
        internal static bool Active => !string.IsNullOrEmpty(Output);
        private static readonly string Output = Environment.GetEnvironmentVariable("DUEL_CAPTURE");
        internal const float Step = 1f / 30;
        private static readonly HashSet<string> taken = new HashSet<string>();
        private static readonly Vector2[] raw = new Vector2[21];
        private static readonly Vector2[] shape =
        {
            new Vector2(0,-.54f),
            new Vector2(-.32f,-.28f), new Vector2(-.57f,-.11f), new Vector2(-.73f,.095f), new Vector2(-.91f,.21f),
            new Vector2(-.31f,.36f), new Vector2(-.38f,.73f), new Vector2(-.42f,.99f), new Vector2(-.45f,1.18f),
            new Vector2(-.07f,.43f), new Vector2(-.08f,.88f), new Vector2(-.08f,1.17f), new Vector2(-.08f,1.36f),
            new Vector2(.16f,.39f), new Vector2(.2f,.79f), new Vector2(.24f,1.02f), new Vector2(.26f,1.19f),
            new Vector2(.37f,.29f), new Vector2(.47f,.57f), new Vector2(.52f,.76f), new Vector2(.57f,.91f)
        };
        private static int attempts, arrivals, victories;
        private static Phase previous = Phase.Victory;
        private static float incomingAt, launchAt;
        private static float minPulse, maxPulse;
        private static bool failed;
        private static string pending;

        private static void Test(bool condition, string name)
        {
            if (condition || failed) return;
            failed = true;
            Debug.LogError("REPLAY FAIL " + name);
            Application.Quit(3);
        }

        private static void ValidateDistance(PalmCamera tracker)
        {
            using var range = new FaceRange();
            range.Observe(1, 1, 0);
            Test(range.Scale == 1, "reference distance");
            range.Observe(1.5f, 1.5f, .2f);
            range.Tick(.4f, .2f);
            Test(range.Scale > .667f && range.Scale < .8f, "smooth live radius change");
            range.Tick(1, .6f);
            Test(Mathf.Abs(range.Scale - 2f / 3) < .005f, "hold through occlusion");
            range.Observe(3, 3, 1);
            range.Tick(2, 1);
            Test(Mathf.Abs(range.Scale - .5f) < .001f, "close radius floor");
            range.Tick(4, 2);
            Test(range.Scale > .99f, "lost face recovery");
            range.Observe(.65f, .65f, 4);
            range.Tick(4.2f, .2f);
            Test(range.Scale <= 1, "far radius cap");
            string sample = Environment.GetEnvironmentVariable("DUEL_FACE_SAMPLE");
            if (string.IsNullOrEmpty(sample)) return;
            var photo = new Texture2D(2, 2);
            Test(photo.LoadImage(File.ReadAllBytes(sample)), "load detector sample");
            tracker.Probe(photo);
            Debug.Log($"REPLAY native face scale={tracker.CollisionScale:F3}");
            Test(tracker.CollisionScale >= .5f && tracker.CollisionScale < .9f, "native face detection");
            UnityEngine.Object.Destroy(photo);
            TestFrame(tracker, 480);
            tracker.Left.Forget();
            tracker.Right.Forget();
            Test(tracker.CollisionScale == 1, "reset video input");
        }

        private static void ValidateHands(PalmCamera tracker)
        {
            string sample = Environment.GetEnvironmentVariable("DUEL_HAND_SAMPLE");
            if (!string.IsNullOrEmpty(sample))
            {
                // MediaPipe's woman_hands.jpg has the subject's right hand above her left.
                var photo = new Texture2D(2, 2);
                Test(photo.LoadImage(File.ReadAllBytes(sample)), "load reference photo");
                tracker.Probe(photo);
                Debug.Log($"REPLAY native input: L={tracker.Left.Center:F3} open={tracker.Left.Open}, R={tracker.Right.Center:F3} open={tracker.Right.Open}");
                Test(tracker.Left.Fresh && tracker.Right.Fresh, "native two-hand detection");
                Test(tracker.Left.Center.y < -.05f && tracker.Right.Center.y > .05f && tracker.Left.Center.x > 0,
                    "mirrored webcam handedness");
                UnityEngine.Object.Destroy(photo);
                tracker.Left.Forget();
                tracker.Right.Forget();
            }
            string thumb = Environment.GetEnvironmentVariable("DUEL_THUMB_SAMPLE");
            if (!string.IsNullOrEmpty(thumb))
            {
                var photo = new Texture2D(2, 2);
                Test(photo.LoadImage(File.ReadAllBytes(thumb)), "load thumb sample");
                for (int i = 0; i < 3; ++i)
                {
                    tracker.Left.Forget();
                    tracker.Right.Forget();
                    tracker.Probe(photo);
                }
                Test(tracker.Right.Fresh && !tracker.Right.Open && !tracker.Left.Fresh,
                    "native right-hand thumbnail is not an open pushing palm");
                UnityEngine.Object.Destroy(photo);
                tracker.Left.Forget();
                tracker.Right.Forget();
            }
            var hand = new PalmTrack();
            var push = new PalmPush();
            Vector2 center = PalmTrack.FindCenter(shape);
            for (int i = 0; i <= 90; i++)
            {
                float now = i / 30f;
                // A lateral sweep and a widening hand should not simulate forward motion.
                float span = 1 + .6f * Mathf.Sin(6 * now);
                for (int j = 0; j < shape.Length; j++)
                    raw[j] = Vector2.Scale(shape[j] - center, new Vector2(span, 1)) * .15f
                        + Vector2.right * (.21f * Mathf.Sin(4 * now));
                hand.Sample(raw, now, tracker.reach);
                Test(!push.Read(hand, now, .205f), "rejected lateral sweep / rotation");
                hand.BeginFrame();
                Test(!hand.Fresh && hand.Visible(now + .094f) && !hand.Visible(now + .105f), "100 ms hold");
            }
            Debug.Log("REPLAY checked dropout hold and rejected false pushes.");
        }

        private static void Sample(DuelFlow game, bool left, Vector2 target, float scale = 1)
        {
            Vector2 center = PalmTrack.FindCenter(shape);
            for (int i = 0; i < shape.Length; ++i)
            {
                Vector2 p = (shape[i] - center) * (.154f * scale);
                if (left) p.x = -p.x;
                raw[i] = target / (1080 * game.tracker.reach) + p;
            }
            (left ? game.tracker.Left : game.tracker.Right).Sample(raw, game.Clock, game.tracker.reach);
        }

        private static Vector2 Trace(SpiritOrb[] path, float t)
        {
            float p = Mathf.Clamp01(t) * (path.Length - 1);
            int n = (int)p;
            return Vector2.Lerp(path[n].Position, path[Math.Min(n + 1, path.Length - 1)].Position, p - n);
        }

        // No real webcam is used in screenshots. The top-left red square should
        // appear at top right after projection, including after a frame resize.
        private static void TestFrame(PalmCamera tracker, int width)
        {
            var pattern = new Texture2D(width, 360, TextureFormat.RGBA32, false);
            var pixels = new Color32[width * 360];
            for (int y = 0; y < 360; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = y >= 180 ? (x < width / 2 ? Color.red : Color.cyan)
                    : (x < width / 2 ? Color.yellow : Color.blue);
            pattern.SetPixels32(pixels);
            pattern.Apply();
            tracker.Probe(pattern);
            UnityEngine.Object.Destroy(pattern);
        }

        public static void Feed(DuelFlow game)
        {
            if (previous != game.State)
            {
                var from = previous;
                previous = game.State;
                Debug.Log($"REPLAY {previous} t={game.Clock:F2} swords={game.Swords} yin={game.Red} yang={game.Blue}");
                if (previous == Phase.Summon)
                {
                    attempts++;
                    if (attempts == 1)
                    {
                        ValidateHands(game.tracker);
                        ValidateDistance(game.tracker);
                    }
                    if (attempts == 2) TestFrame(game.tracker, 480);
                    if (attempts == 3) TestFrame(game.tracker, 640);
                    if (victories == 2)
                    {
                        Test(attempts == 4 && arrivals == 3, "retry / replay cycle");
                        Debug.Log("REPLAY PASS: both failures, uninterrupted 3s flight, completed seal, independent single-hand pushes and two full games.");
                        Application.Quit();
                        return;
                    }
                }
                if (previous == Phase.Launch) launchAt = game.Clock;
                if (previous == Phase.SwordsReady || previous == Phase.Counter)
                {
                    minPulse = 2;
                    maxPulse = 0;
                }
                if (previous == Phase.Launch || previous == Phase.Return)
                    Test(maxPulse - minPulse > .15f, "visible push pulse");
                if (previous == Phase.Incoming)
                {
                    if (from == Phase.Launch)
                        Test(Mathf.Abs(game.Clock - launchAt - 1) < .035f, "one second rider view");
                    else Test(from == Phase.Hit, "retry from hit");
                    arrivals++;
                    incomingAt = game.Clock;
                    Test(game.Swords == 16 && game.Red == 0 && game.Blue == 0, "clean incoming");
                }
                if (previous == Phase.Hit || previous == Phase.Arrest)
                    Test(Mathf.Abs(game.Clock - incomingAt - 3) < .049f, "incoming duration");
                if (previous == Phase.Victory) victories++;
            }
            Test(game.Clock < 65, "round timed out");
            float age = game.Age;
            var guide = game.guide;
            if (attempts == 2)
            {
                // Move closer mid-cast and complete the defence at minimum radius.
                game.tracker.ProbeRange(game.State == Phase.Summon && age < 1.6f ? 1 : 2, game.Clock);
                if (game.State == Phase.Summon && age < 1.5f)
                    Test(game.tracker.CollisionScale > .99f, "normal cast radius");
                if (game.State == Phase.Incoming || game.State == Phase.Summon && age > 2.3f)
                    Test(game.tracker.CollisionScale < .51f, "live close-up cast radius");
            }
            switch (game.State)
            {
                case Phase.Summon:
                    if (attempts == 1)
                    {
                        if (age < .37f) Sample(game, true, guide.swords[0].Position);
                        else if (age < .83f) Sample(game, false, guide.swords[2].Position);
                        else if (age < 1.1f) Sample(game, false, guide.swords[0].Position);
                        if (age < .83f) Test(game.Swords == 0, "hand or sequence ignored");
                        if (age > 1.35f) Test(game.Swords == 1, "first shot only");
                    }
                    else
                    {
                        // The second round tests a fast sweep at a 15 Hz camera rate.
                        if (victories > 0 && Time.frameCount % 2 != 0) break;
                        Vector2 p = Trace(guide.swords, (age - .68f) / (victories > 0 ? 1.25f : 3.7f));
                        if (age < .68f) p += new Vector2(250, -120) * Mathf.Clamp01(1 - age/.68f);
                        Sample(game, false, p);
                    }
                    break;
                case Phase.SwordsReady:
                    Sample(game, false, new Vector2(300, -82), 1 + .38f * Mathf.InverseLerp(.86f, 1.16f, age));
                    break;
                case Phase.Incoming:
                    if (arrivals == 1)
                    {
                        Sample(game, true, Trace(guide.red, age / 1.8f));
                        if (age > 2) Test(game.Red == 6 && game.Blue == 0, "independent paths");
                    }
                    else if (!game.Formed)
                    {
                        if (age < .76f || age > .84f)
                            Sample(game, true, Trace(guide.red, (age - .26f) / (victories > 0 ? 2.78f : 1.79f)));
                        Sample(game, false, Trace(guide.blue, (age - .14f) / 1.61f));
                    }
                    else
                    {
                        Sample(game, true, Vector2.left * 245);
                        Sample(game, false, Vector2.right * 203, 1 + .6f * Mathf.InverseLerp(2.05f, 2.42f, age));
                    }
                    break;
                case Phase.Arrest:
                    Sample(game, true, Vector2.left * 245);
                    Sample(game, false, Vector2.right * 203);
                    break;
                case Phase.Counter:
                    if (victories == 0) Sample(game, false, new Vector2(338, -64));
                    Sample(game, victories == 0, new Vector2(victories == 0 ? -338 : 338, -64),
                        1 + .35f * Mathf.InverseLerp(1.4f, 1.7f, age));
                    break;
                case Phase.Return:
                    Sample(game, victories == 0, new Vector2(victories == 0 ? -338 : 338, -64));
                    Test(game.LeftPushed == (victories == 0), "either hand may return");
                    break;
                case Phase.Victory:
                    if (age > 1.15f) Sample(game, false, guide.replaySpot.anchoredPosition);
                    break;
            }
        }

        private static void Snapshot(string name, bool take)
        {
            if (!take || !taken.Add(name)) return;
            pending = name;
        }

        public static void Render(DuelFlow game)
        {
            if (pending == null) return;
            string name = pending;
            pending = null;
            var camera = game.stage.lens;
            var canvas = game.guide.GetComponent<Canvas>();
            var rt = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var hud = new GameObject("Capture").AddComponent<Camera>();
            var readback = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            int mask = camera.cullingMask;
            try
            {
                hud.enabled = false;
                hud.orthographic = true;
                hud.orthographicSize = rt.height * .5f;
                hud.targetTexture = rt;
                hud.clearFlags = CameraClearFlags.Depth;
                hud.cullingMask = 1 << 5;
                camera.targetTexture = rt;
                camera.cullingMask &= ~(1 << 5);
                camera.Render();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = hud;
                canvas.planeDistance = 10;
                Canvas.ForceUpdateCanvases();
                hud.Render();
                RenderTexture.active = rt;
                readback.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                readback.Apply();
                File.WriteAllBytes(Path.Combine(Output, name + ".png"), readback.EncodeToPNG());
            }
            finally
            {
                canvas.worldCamera = null;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                camera.cullingMask = mask;
                camera.targetTexture = hud.targetTexture = null;
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(readback);
                UnityEngine.Object.Destroy(hud.gameObject);
            }
        }

        public static void Check(DuelFlow game)
        {
            Phase state = game.State;
            float t = game.Age;
            var stage = game.stage;
            var video = game.guide.playerVideo;
            if (attempts >= 2 && attempts <= 3)
            {
                var source = game.tracker.Preview;
                Test(source && video.isActiveAndEnabled && video.texture == source, "video uses inference frame");
                var size = video.rectTransform.rect.size;
                Test(Mathf.Abs(size.x / size.y - (float)source.width / source.height) < .001f, "camera aspect");
                Test(video.uvRect == new Rect(1,1,-1,-1), "upright mirrored preview");
            }
            var expected = state >= Phase.Incoming ? stage.sealView : stage.swordView;
            var echo = game.guide.instructionEcho.layer;
            Test(echo.transform.parent == game.guide.instruction.transform, "caption echo placement");
            if (state == Phase.SwordsReady || state == Phase.Counter)
            {
                if (t > .16f && t < .22f)
                    Test(echo.isActiveAndEnabled && echo.text == game.guide.instruction.text &&
                        echo.transform.localScale.x > 1.8f && echo.alpha < .5f, "expanding caption echo");
                if (t > .7f) Test(!echo.isActiveAndEnabled, "caption echo finished");
            }
            if (state == Phase.Launch)
                Test(!game.guide.seal.activeSelf && !game.guide.caption.activeSelf, "clear launch shot");
            bool push = state == Phase.SwordsReady || state == Phase.Counter;
            void CheckPalm(SpiritPalm palm, PalmTrack hand)
            {
                bool tracked = hand.Visible(game.Clock);
                Test(palm.pushLabel.gameObject.activeInHierarchy == (push && tracked), "push cue timing");
                if (push && hand.Fresh && t > .05f)
                {
                    float size = palm.transform.localScale.x;
                    minPulse = Mathf.Min(size, minPulse);
                    maxPulse = Mathf.Max(size, maxPulse);
                    Test(palm.pushLabel.transform.parent == palm.transform, "synchronized push label");
                    Test(palm.pushEcho.layer.transform.parent == palm.pushLabel.transform, "push echo placement");
                }
                if (game.Formed && hand.Fresh && (state == Phase.Incoming || state == Phase.Arrest || push || state == Phase.Return))
                    Test(palm.opacity.alpha > .6f, "palm remains visible after seal");
            }
            CheckPalm(game.guide.leftPalm, game.tracker.Left);
            CheckPalm(game.guide.rightPalm, game.tracker.Right);
            Test((stage.lens.transform.position - expected.position).sqrMagnitude < .000001f &&
                Mathf.Abs(Quaternion.Dot(stage.lens.transform.rotation, expected.rotation)) > .999999f &&
                Mathf.Abs(stage.lens.fieldOfView - stage.viewAngle) < .001f, "fixed camera and field of view");
            Snapshot("01-circle", state == Phase.Summon && attempts == 1 && t > .57f);
            Snapshot("02-hand", state == Phase.Summon && attempts == 2 && t > .31f);
            Snapshot("03-swords", state == Phase.Summon && game.Swords == 9);
            Snapshot("04-ready", state == Phase.SwordsReady && t > .69f);
            Snapshot("21-echo", state == Phase.SwordsReady && t > .16f);
            Snapshot("22-push-echo", state == Phase.Counter && t > .23f);
            Snapshot("05-launch", state == Phase.Launch && t > .76f);
            Snapshot("17-lift", state == Phase.Launch && t > .32f);
            Snapshot("18-switch", state == Phase.Incoming && t < .01f);
            Snapshot("06-taiji", state == Phase.Incoming && arrivals == 2 && t > .34f);
            Snapshot("07-arc", state == Phase.Incoming && arrivals == 2 && t > 1.08f);
            Snapshot("19-shield-raised", state == Phase.Incoming && game.Formed);
            Snapshot("08-seal", state == Phase.Incoming && game.Formed && t > 2.74f);
            Snapshot("20-shield-impact", state == Phase.Arrest && t >= Mistbound.AirCombat.CatchSeconds);
            Snapshot("09-counter", state == Phase.Counter && t > .56f);
            Snapshot("10-return", state == Phase.Return && t > .69f);
            Snapshot("11-finish", state == Phase.Victory && t > 1.01f);
            Snapshot("12-timeout", state == Phase.Dispersed && t > .25f);
            Snapshot("13-hit", state == Phase.Hit && t > .36f);
            Snapshot("14-caught", state == Phase.Arrest && t > .32f);
            Snapshot("15-deadline", state == Phase.Incoming && arrivals == 1 && t > 2.94f);
            Snapshot("16-prepare", state == Phase.Hit && t > 1.17f);
        }
    }
}
#endif
