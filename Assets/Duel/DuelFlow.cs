using UnityEngine;

namespace CloudDuel
{
    public enum Phase
    {
        Summon, Dispersed, SwordsReady, Launch, Incoming, Hit, Arrest, Counter, Return, Victory
    }

    public sealed class DuelFlow : MonoBehaviour
    {
        public PalmCamera tracker;
        public DuelGuide guide;
        public DuelStage stage;

        [Header("施法时间（秒）")]
        [Min(1)] public float summonSeconds = 15;
        [Min(1)] public float incomingSeconds = 3;
        [Min(.25f)] public float retrySeconds = 1.6f;
        [Header("触碰与推掌")]
        [Range(30, 200)] public float swordRadius = 148;
        [Range(35, 250)] public float sealRadius = 224;
        [Range(.10f, .45f)] public float pushGrowth = .205f;

        public const float LaunchSeconds = 1f;
        public const float ArrestSeconds = .56f;
        public const float ReturnSeconds = 1.92f;
        private const float ReplayHold = .85f;

        public Phase State { get; private set; }
        public float Clock { get; private set; }
        public float Age => Clock - entered;
        public int Swords { get; private set; }
        public int Red { get; private set; }
        public int Blue { get; private set; }
        public bool Formed => Red == guide.red.Length && Blue == guide.blue.Length;
        public float Flight => Mathf.Clamp01(Age / incomingSeconds);
        public float SummonLeft => Swords == 0 ? 1 : Mathf.Clamp01(1 - (Clock - firstHit) / summonSeconds);
        public float ReplayProgress => replayHeld / ReplayHold;
        public bool MasterView => State >= Phase.Incoming;
        public bool LeftPushed { get; private set; }
        private readonly PalmPush leftPush = new PalmPush();
        private readonly PalmPush rightPush = new PalmPush();
        private float entered, firstHit, replayHeld;
        private bool playable;

        private void Start()
        {
            Application.targetFrameRate = 60;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !CLOUD_DUEL_REPLAY
            // Override windowed preferences left by the previous player.
            StartCoroutine(EnterBorderless());
#endif
            stage.Prepare(this);
            guide.Prepare(this);
            Enter(Phase.Summon);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !CLOUD_DUEL_REPLAY
        private System.Collections.IEnumerator EnterBorderless()
        {
            int width = Display.main.systemWidth, height = Display.main.systemHeight;
            if (width <= 0 || height <= 0)
            {
                width = Screen.currentResolution.width;
                height = Screen.currentResolution.height;
            }
            Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
            // The splash screen and saved player preferences can still be active on frame one.
            yield return new WaitForSecondsRealtime(.55f);
            if (Screen.fullScreenMode != FullScreenMode.FullScreenWindow)
            {
                Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
                Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
                yield return new WaitForSecondsRealtime(.55f);
            }
            Debug.Log($"Cloud Duel: display {Screen.fullScreenMode} {Screen.width}x{Screen.height}, desktop {width}x{height}, batch={Application.isBatchMode}");
        }
#endif

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
            float dt = Time.unscaledDeltaTime;
#if CLOUD_DUEL_REPLAY
            if (DuelReplay.Active) dt = DuelReplay.Step;
#endif
            if (playable && tracker.Started) Clock += dt;
            tracker.Poll(Clock, dt);
#if CLOUD_DUEL_REPLAY
            if (DuelReplay.Active) DuelReplay.Feed(this);
#endif
            playable = tracker.Started;
            if (playable) Advance();
            stage.Display(Clock, playable ? dt : 0);
            guide.Display(Clock);
#if CLOUD_DUEL_REPLAY
            if (DuelReplay.Active) DuelReplay.Check(this);
#endif
        }

#if CLOUD_DUEL_REPLAY
        private void LateUpdate() => DuelReplay.Render(this);
#endif

        private void Advance()
        {
            switch (State)
            {
                case Phase.Summon:
                    if (Swords > 0 && SummonLeft <= 0)
                    {
                        Enter(Phase.Dispersed);
                        break;
                    }
                    int before = Swords;
                    Swords = Trace(tracker.Right, guide.swords, Swords, swordRadius);
                    if (before == 0 && Swords > 0) firstHit = Clock;
                    if (Swords == guide.swords.Length) Enter(Phase.SwordsReady);
                    break;

                case Phase.Dispersed:
                    if (Age >= retrySeconds) Enter(Phase.Summon);
                    break;

                case Phase.SwordsReady:
                case Phase.Counter:
                    // Discard the gesture that hit the last orb. Only a new motion may release.
                    if (Age < .18f) break;
                    bool left = leftPush.Read(tracker.Left, Clock, pushGrowth);
                    bool right = rightPush.Read(tracker.Right, Clock, pushGrowth);
                    if (left || right)
                    {
                        LeftPushed = left && !right;
                        Enter(State == Phase.Counter ? Phase.Return : Phase.Launch);
                    }
                    break;

                case Phase.Launch:
                    if (Age + .0001f >= LaunchSeconds) Enter(Phase.Incoming);
                    break;

                case Phase.Incoming:
                    if (!Formed && Age <= incomingSeconds + .0001f)
                    {
                        Red = Trace(tracker.Left, guide.red, Red, sealRadius);
                        Blue = Trace(tracker.Right, guide.blue, Blue, sealRadius);
                        if (Formed) stage.SealReady();
                    }
                    if (Age + .0001f >= incomingSeconds)
                        Enter(Formed ? Phase.Arrest : Phase.Hit);
                    break;

                case Phase.Hit:
                    if (Age >= retrySeconds) Enter(Phase.Incoming);
                    break;

                case Phase.Arrest:
                    if (Age >= ArrestSeconds) Enter(Phase.Counter);
                    break;

                case Phase.Return:
                    if (Age >= ReturnSeconds) Enter(Phase.Victory);
                    break;

                case Phase.Victory:
                    PalmTrack hand = tracker.Right;
                    if (Age < .55f || !hand.Visible(Clock) || !hand.Open ||
                        Vector2.Distance(hand.Cursor, guide.replaySpot.anchoredPosition) > 86)
                        replayHeld = 0;
                    else if (hand.Fresh)
                        replayHeld += Mathf.Min(.075f, Clock - lastReplaySample);
                    if (hand.Fresh) lastReplaySample = Clock;
                    if (replayHeld >= ReplayHold || Input.GetKeyDown(KeyCode.R)) Enter(Phase.Summon);
                    break;
            }
        }

        private float lastReplaySample;

        private void Enter(Phase phase)
        {
            State = phase;
            entered = Clock;
            leftPush.Reset();
            rightPush.Reset();
            if (phase == Phase.Summon)
            {
                Swords = 0;
                LeftPushed = false;
            }
            if (phase == Phase.Summon || phase == Phase.Incoming)
            {
                Red = Blue = 0;
                replayHeld = 0;
            }
            guide.SetPhase();
            stage.SetPhase();
        }

        // Segment tests also catch a quick pass between two camera samples.
        private int Trace(PalmTrack palm, SpiritOrb[] path, int index, float radius)
        {
            if (!palm.Fresh || index == path.Length) return index;
            radius *= tracker.CollisionScale;
            Vector2 start = palm.Connected && Age > .05f ? palm.Previous : palm.Cursor;
            Vector2 delta = palm.Cursor - start;
            float lengthSquared = delta.sqrMagnitude;
            float last = 0;
            while (index < path.Length)
            {
                Vector2 target = path[index].Position;
                float t = lengthSquared > .01f ? Mathf.Clamp01(Vector2.Dot(target - start, delta) / lengthSquared) : 1;
                if (t < last || (start + t * delta - target).sqrMagnitude > radius * radius) break;
                path[index].Burst(Clock);
                stage.Touch(index, target, path == guide.swords, path == guide.red);
                index++;
                last = t;
            }
            return index;
        }
    }
}
