using System;
using System.IO;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Mediapipe.Unity.Experimental;
using UnityEngine;

namespace CloudDuel
{
    public sealed class PalmCamera : MonoBehaviour
    {
        [Range(.85f, 2.4f)] public float reach = 1.48f;
        [Header("约 1.5 米时占摄像头画面宽度的比例")]
        [Range(.04f, .18f)] public float faceReference = .09f;
        [Range(.015f, .08f)] public float eyeReference = .036f;
        private readonly FaceRange distance = new FaceRange();
        public float CollisionScale => distance.Scale;
        public readonly PalmTrack Left = new PalmTrack();
        public readonly PalmTrack Right = new PalmTrack();

        private readonly Vector2[][] points = { new Vector2[21], new Vector2[21] };
        private readonly float[] rightProbability = new float[2];
        private WebCamTexture cameraTexture;
        private TextureFrame frame;
        private HandLandmarker detector;
        private HandLandmarkerResult result;
        private int device;
        private long timestamp = -1;
        private float lastFrame, opened;
        private bool hasFrames, unavailable, mirroredInput;
        public bool Failed => unavailable || (Time.unscaledTime - lastFrame > 4f);
        public bool Started => hasFrames && !unavailable && Time.unscaledTime - lastFrame <= .45f;
        // Borrow the exact frame used for inference. No second camera or readback.
        public Texture Preview => Started ? frame?.texture : null;

        private void OnEnable()
        {
#if CLOUD_DUEL_REPLAY
            if (DuelReplay.Active) { hasFrames = true; return; }
#endif
            StartCamera();
        }

        private void CreateDetector()
        {
            if (detector != null) return;
            // Reading bytes keeps the native loader independent of Windows path encoding.
            string model = Path.Combine(Application.streamingAssetsPath, "hand_landmarker.task");
            var options = new HandLandmarkerOptions(
                new BaseOptions(modelAssetBuffer: File.ReadAllBytes(model)),
                runningMode: RunningMode.VIDEO, numHands: 2);
            detector = HandLandmarker.CreateFromOptions(options);
            result = HandLandmarkerResult.Alloc(2);
            Debug.Log("Cloud Duel: native two-hand model ready.");
        }

        private void StartCamera()
        {
            unavailable = false;
            hasFrames = false;
            opened = lastFrame = Time.unscaledTime;
            try
            {
                WebCamDevice[] devices = WebCamTexture.devices;
                if (devices.Length == 0)
                {
                    unavailable = true;
                    return;
                }
                device %= devices.Length;
                CreateDetector();
                cameraTexture = new WebCamTexture(devices[device].name, 640, 480, 30);
                cameraTexture.Play();
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                unavailable = true;
            }
        }

        public void Poll(float now, float dt)
        {
            Left.BeginFrame();
            Right.BeginFrame();
            distance.Tick(now, dt);
#if CLOUD_DUEL_REPLAY
            if (DuelReplay.Active) { lastFrame = Time.unscaledTime; return; }
#endif
            if (Input.GetKeyDown(KeyCode.M))
            {
                mirroredInput = !mirroredInput;
                Left.Forget();
                Right.Forget();
            }
            if (Input.GetKeyDown(KeyCode.C) || (Failed && Time.unscaledTime - opened > 6f))
            {
                if (Input.GetKeyDown(KeyCode.C)) device++;
                ReleaseCamera();
                StartCamera();
                return;
            }
            if (!cameraTexture || unavailable || !cameraTexture.didUpdateThisFrame ||
                cameraTexture.width <= 16 || cameraTexture.height <= 16) return;

            lastFrame = Time.unscaledTime;
            try
            {
                ProcessFrame(cameraTexture, cameraTexture.videoVerticallyMirrored, cameraTexture.videoRotationAngle, now);
                if (!hasFrames) Debug.Log("Cloud Duel: first camera inference complete.");
                hasFrames = true;
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                unavailable = true;
                ReleaseCamera();
            }
        }

        private void ProcessFrame(Texture source, bool inverted, int angle, float now)
        {
            if (frame == null || frame.width != source.width || frame.height != source.height)
            {
                frame?.Dispose();
                frame = new TextureFrame(source.width, source.height);
                Debug.Log($"Cloud Duel: camera frames {frame.width}x{frame.height}.");
            }
            // Feed the model a camera image. Mirror only the projected cursor and palm
            // so the player's anatomical hand and the screen direction agree.
            frame.ReadTextureOnCPU(source, flipHorizontally: mirroredInput, flipVertically: !inverted);
            using var image = frame.BuildCPUImage();
            timestamp = Math.Max(timestamp + 1, (long)(Time.realtimeSinceStartupAsDouble * 1000));
            var orientation = new ImageProcessingOptions(rotationDegrees: angle);
            if (detector.TryDetectForVideo(image, timestamp, orientation, ref result))
                ReadHands(now);
            distance.Sample(frame, orientation, timestamp, now, faceReference, eyeReference);
        }

#if CLOUD_DUEL_REPLAY
        internal void ProbeRange(float ratio, float now) => distance.Observe(ratio, ratio, now);

        internal void Probe(Texture2D photo)
        {
            CreateDetector();
            distance.Reset();
            ProcessFrame(photo, false, 0, 0);
        }
#endif

        private void ReadHands(float now)
        {
            float aspect = (float)frame.width / frame.height;
            int count = 0;
            for (int i = 0; i < result.handLandmarks.Count && count < 2; i++)
            {
                var landmarks = result.handLandmarks[i].landmarks;
                if (landmarks == null || landmarks.Count != 21) continue;
                for (int j = 0; j < landmarks.Count; j++)
                    points[count][j] = new Vector2((.5f - landmarks[j].x) * aspect, .5f - landmarks[j].y);

                float probability = .5f;
                if (i < result.handedness.Count && result.handedness[i].categories.Count > 0)
                {
                    var side = result.handedness[i].categories[0];
                    probability = side.categoryName == "Right" ? side.score : 1 - side.score;
#if CLOUD_DUEL_REPLAY
                    if (DuelReplay.Active)
                        Debug.Log($"REPLAY label={side.categoryName} confidence={side.score:F3} position={PalmTrack.FindCenter(points[count]):F3}");
#endif
                }
                rightProbability[count] = probability;
                count++;
            }
            if (count == 0) return;

            // Confidence and wrist continuity jointly identify the two hands when labels overlap.
            float firstRight = AssignmentCost(0, Right, true, now);
            float firstLeft = AssignmentCost(0, Left, false, now);
            if (count == 2)
            {
                firstRight += AssignmentCost(1, Left, false, now);
                firstLeft += AssignmentCost(1, Right, true, now);
            }
            bool rightFirst = firstRight < firstLeft;
            (rightFirst ? Right : Left).Sample(points[0], now, reach);
            if (count == 2) (rightFirst ? Left : Right).Sample(points[1], now, reach);
        }

        private float AssignmentCost(int index, PalmTrack hand, bool right, float now)
        {
            float labelCost = right ? 1 - rightProbability[index] : rightProbability[index];
            if (now - hand.Seen > .2f) return labelCost + .45f;
            float distance = Vector2.Distance(hand.Center, PalmTrack.FindCenter(points[index]));
            return labelCost + Mathf.Min(distance * 4.5f, .98f);
        }

        private void ReleaseCamera()
        {
            distance.Reset();
            if (cameraTexture)
            {
                cameraTexture.Stop();
                Destroy(cameraTexture);
                cameraTexture = null;
            }
            frame?.Dispose();
            frame = null;
            Left.Forget();
            Right.Forget();
        }

        private void OnDisable()
        {
            ReleaseCamera();
            distance.Dispose();
            (detector as IDisposable)?.Dispose();
            detector = null;
            timestamp = -1;
        }
    }
}
