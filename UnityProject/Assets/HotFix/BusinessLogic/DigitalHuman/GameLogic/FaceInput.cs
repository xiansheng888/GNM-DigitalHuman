using System;
using System.Collections.Generic;
using UnityEngine;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.FaceLandmarker;
using Unity.Collections;

namespace DigitalHuman
{
    // One CPU video graph per session. Reuse the pixel buffer until the synchronous call returns.
    public sealed class FaceInput : IDisposable
    {
        readonly FaceLandmarker tracker;
        FaceLandmarkerResult result = FaceLandmarkerResult.Alloc(1, true);
        readonly Dictionary<string, float> weights = new Dictionary<string, float>();
        Color32[] pixels;
        NativeArray<Color32> upright;
        long previous;
        // Eye opening is measured relative to each eye's width, independent of camera distance.
        sealed class Eyelid
        {
            readonly float[] window = new float[15];
            int count;
            float open = .15f;
            public float Closure { get; private set; }
            public bool Calibrating => count < window.Length;
            public void Reset() { count = 0; }
            public void Update(float ratio, float score)
            {
                if (Calibrating)
                {
                    window[count++] = ratio;
                    if (!Calibrating)
                    {
                        Array.Sort(window);
                        // Ignore brief blinks and outliers while learning the neutral pose.
                        open = Mathf.Clamp(window[10], .072f, .36f);
                    }
                }
                float fraction = ratio / open;
                float byGeometry = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.78f, .28f, fraction));
                // A high network blink score alone can reflect gaze or a naturally narrow eyelid.
                float confidence = Mathf.InverseLerp(.35f, .88f, score);
                Closure = byGeometry * Mathf.Lerp(.82f, 1f, confidence);
            }
        }
        readonly Eyelid left = new Eyelid(), right = new Eyelid();
        public bool Calibrating => left.Calibrating || right.Calibrating;
        public void Calibrate() { left.Reset(); right.Reset(); }
        public Vector3 Pose { get; private set; }
        public FaceInput(byte[] model)
        {
            tracker = FaceLandmarker.CreateFromOptions(new FaceLandmarkerOptions(
                new BaseOptions(modelAssetBuffer: model), RunningMode.VIDEO, outputFaceBlendshapes: true));
        }
        public bool Track(WebCamTexture cam)
        {
            pixels = cam.GetPixels32(pixels != null && pixels.Length == cam.width * cam.height ? pixels : null);
            if (!Detect(pixels, cam.width, cam.height, cam.videoVerticallyMirrored, cam.videoRotationAngle))
                return false;

            // The GNM head faces -Z. Convert image-space pitch and yaw to the
            // avatar's own directions before the controller clamps and smooths them.
            Pose = new Vector3(-Pose.x, -Pose.y, Pose.z);
            return true;
        }
        public bool Detect(Color32[] raw, int w, int h, bool flipped, int angle)
        {
            if (!upright.IsCreated || upright.Length != raw.Length)
            {
                if (upright.IsCreated) upright.Dispose();
                upright = new NativeArray<Color32>(raw.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }
            int width = (angle % 180 == 0) ? w : h;
            for (int y = 0; y < h; y++)
            {
                int row = (flipped ? y : h - 1 - y) * w;
                for (int x = 0; x < w; x++)
                {
                    int dst = angle == 90 ? x * h + h - 1 - y : angle == 180 ? (h - 1 - y) * w + w - 1 - x : angle == 270 ? (w - 1 - x) * h + y : y * w + x;
                    upright[dst] = raw[row + x];
                }
            }
            using var image = new Mediapipe.Image(Mediapipe.ImageFormat.Types.Format.Srgba, width, raw.Length / width,
                width * 4, upright.Reinterpret<byte>(4));
            previous = Math.Max(previous + 1, (long)(Time.realtimeSinceStartupAsDouble * 1000));
            weights.Clear();
            if (!tracker.TryDetectForVideo(image, previous, null, ref result) || result.faceBlendshapes.Count == 0)
                return false;
            foreach (var item in result.faceBlendshapes[0].categories)
                weights[item.categoryName] = item.score;

            var pts = result.faceLandmarks[0].landmarks;
            var l = pts[33]; var r = pts[263]; var nose = pts[1];
            float dx = Mathf.Max(.025f, r.x - l.x);
            float aspect = (float)(raw.Length / width) / width;
            float Gap(int first, int second)
            {
                float x = pts[first].x - pts[second].x;
                float y = (pts[first].y - pts[second].y) * aspect;
                return Mathf.Sqrt(x * x + y * y);
            }
            float leftGap = (Gap(386, 374) + Gap(385, 380) + Gap(387, 373)) / 3;
            float rightGap = (Gap(159, 145) + Gap(158, 153) + Gap(160, 144)) / 3;
            left.Update(leftGap / Mathf.Max(.01f, Gap(362, 263)), Read("eyeBlinkLeft"));
            right.Update(rightGap / Mathf.Max(.01f, Gap(33, 133)), Read("eyeBlinkRight"));
            Pose = new Vector3(Mathf.Clamp(((nose.y - (l.y + r.y) * .5f) * aspect / dx - .38f) * 55, -20, 20),
                Mathf.Clamp((nose.x - (l.x + r.x) * .5f) / dx * 76, -34, 34), Mathf.Atan2((r.y - l.y) * aspect, dx) * Mathf.Rad2Deg);
            return true;
        }
        float Read(string name) => weights.TryGetValue(name, out var v) ? v : 0;
        public float Weight(string name)
        {
            // MediaPipe categories and GNM OpenXR controls have different ordering and ranges.
            switch (name)
            {
                case "jaw_drop": return Read("jawOpen") * 1.45f;
                case "jaw_thrust": return Read("jawForward");
                case "jaw_sideways_left": return Read("jawLeft");
                case "jaw_sideways_right": return Read("jawRight");
                case "mouth_left": return Read("mouthLeft");
                case "mouth_right": return Read("mouthRight");
                case "lips_toward": return Read("mouthClose");
                case "eyes_closed_l": return left.Closure;
                case "eyes_closed_r": return right.Closure;
                case "lip_corner_puller_l": return Read("mouthSmileLeft");
                case "lip_corner_puller_r": return Read("mouthSmileRight");
                case "lip_corner_depressor_l": return Read("mouthFrownLeft");
                case "lip_corner_depressor_r": return Read("mouthFrownRight");
                case "lip_pucker_l": case "lip_pucker_r": return Read("mouthPucker");
                case "lip_funneler_lb": case "lip_funneler_lt": case "lip_funneler_rb": case "lip_funneler_rt": return Read("mouthFunnel");
                case "lip_stretcher_l": return Read("mouthStretchLeft");
                case "lip_stretcher_r": return Read("mouthStretchRight");
                case "upper_lip_raiser_l": return Read("mouthUpperUpLeft");
                case "upper_lip_raiser_r": return Read("mouthUpperUpRight");
                case "lower_lip_depressor_l": return Read("mouthLowerDownLeft") * .60f;
                case "lower_lip_depressor_r": return Read("mouthLowerDownRight") * .60f;
                case "lip_pressor_l": return Read("mouthPressLeft");
                case "lip_pressor_r": return Read("mouthPressRight");
                case "brow_lowerer_l": return Read("browDownLeft");
                case "brow_lowerer_r": return Read("browDownRight");
                case "inner_brow_raiser_l": case "inner_brow_raiser_r": return Read("browInnerUp");
                case "outer_brow_raiser_l": return Read("browOuterUpLeft");
                case "outer_brow_raiser_r": return Read("browOuterUpRight");
                case "cheek_puff_l": case "cheek_puff_r": return Read("cheekPuff");
                case "cheek_raiser_l": return Read("cheekSquintLeft");
                case "cheek_raiser_r": return Read("cheekSquintRight");
                case "lid_tightener_l": return Read("eyeSquintLeft") * .32f;
                case "lid_tightener_r": return Read("eyeSquintRight") * .32f;
                case "upper_lid_raiser_l": return Read("eyeWideLeft");
                case "upper_lid_raiser_r": return Read("eyeWideRight");
                default: return 0;
            }
        }
        public void Dispose()
        {
            ((IDisposable)tracker).Dispose();
            if (upright.IsCreated) upright.Dispose();
        }
    }
}
