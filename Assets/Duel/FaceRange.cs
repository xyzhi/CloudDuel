using System;
using System.IO;
using Mediapipe.Tasks.Components.Containers;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.FaceDetector;
using Mediapipe.Unity.Experimental;
using UnityEngine;

namespace CloudDuel
{
    // Relative screen size, not metric depth. Use the same image as the hands.
    internal sealed class FaceRange : IDisposable
    {
        private FaceDetector detector;
        private DetectionResult result;
        private long nextSample;
        private bool disabled;
        private float lastSeen = float.NegativeInfinity;
        private float target = 1;
        public float Scale { get; private set; } = 1;

        public void Sample(TextureFrame frame, ImageProcessingOptions orientation, long timestamp,
            float now, float faceReference, float eyeReference)
        {
            if (disabled || timestamp < nextSample) return;
            nextSample = timestamp + 200;
            try
            {
                if (detector == null)
                {
                    var model = Path.Combine(Application.streamingAssetsPath, "blaze_face_short_range.tflite");
                    var options = new FaceDetectorOptions(new BaseOptions(modelAssetBuffer: File.ReadAllBytes(model)),
                        runningMode: RunningMode.VIDEO, minDetectionConfidence: .55f, numFaces: 3);
                    detector = FaceDetector.CreateFromOptions(options);
                    result = DetectionResult.Alloc(3);
                    Debug.Log("Cloud Duel: face detector ready.");
                }
                // Each MediaPipe task takes ownership of its Image wrapper.
                // Reuse the existing CPU texture without another webcam read.
                using var image = frame.BuildCPUImage();
                if (!detector.TryDetectForVideo(image, timestamp, orientation, ref result)) return;
                int width = frame.width, height = frame.height;

                float best = float.NegativeInfinity, face = 0, eyes = 0;
                foreach (var detection in result.detections)
                {
                    var box = detection.boundingBox;
                    var points = detection.keypoints;
                    if (points == null || points.Count < 2 || box.right <= box.left) continue;
                    float span = (box.right - box.left) / (float)width;
                    float dx = points[0].x - points[1].x;
                    float dy = (points[0].y - points[1].y) * height / width;
                    float gap = Mathf.Sqrt(dx * dx + dy * dy);
                    // Ignore strong profiles. Prefer a large, centred face over a bystander.
                    if (gap < .23f * span || gap > .62f * span) continue;
                    float offset = Mathf.Abs((box.left + box.right) * .5f / width - .5f);
                    float score = span / (1 + 4 * offset);
                    if (score <= best) continue;
                    best = score;
                    face = span;
                    eyes = gap;
                }
                if (face > 0) Observe(face / faceReference, eyes / eyeReference, now);
            }
            catch (Exception e)
            {
                disabled = true;
                Debug.LogWarning("Cloud Duel: face adjustment unavailable, using default radii. " + e.Message);
                Reset();
            }
        }

        internal void Observe(float faceRatio, float eyeRatio, float now)
        {
            target = Mathf.Clamp(1 / (.6f * faceRatio + .4f * eyeRatio), .5f, 1);
            if (float.IsNegativeInfinity(lastSeen)) Scale = target;
            lastSeen = now;
        }

        public void Tick(float now, float dt)
        {
            // A hand can briefly cover the face during a cast.
            bool lost = now - lastSeen > 1.2f;
            Scale = Mathf.Lerp(Scale, lost ? 1 : target, 1 - Mathf.Exp(-dt * (lost ? 3 : 9)));
        }

        public void Reset()
        {
            nextSample = 0;
            lastSeen = float.NegativeInfinity;
            Scale = target = 1;
        }

        public void Dispose()
        {
            (detector as IDisposable)?.Dispose();
            detector = null;
            disabled = false;
            Reset();
        }
    }
}
