using System;
using System.IO;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif
namespace DigitalHuman
{
    public sealed class PortraitStudio : MonoBehaviour
    {
        public Mesh[] heads;
        [HideInInspector] public string knowledgeProfile;
#if UNITY_EDITOR
        public static string LocalProfile()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../KnowledgeData/lan/client.json"));
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
#endif
        public Font uiFont;
        public TextAsset model;
        public SkinnedMeshRenderer face;
        public Light key, edge;
        public Renderer backdrop;
        public float intensity = 1;
        public int avatar, stage;
        public PresenterLook Look { get; private set; }
        public bool Demo { get; private set; }
        public bool Tracking => cam != null;
        public WebCamTexture PreviewFeed => cam && cam.isPlaying && receivedFrame ? cam : null;
        bool receivedFrame;
        public bool Listening => mic != null;
        public bool VoiceDialogue { get; set; }
        public bool ManualMic => Listening && !(Recording && borrowed);
        bool[] mouthChannels;

        static bool IsMouthChannel(string name)
        {
            return name.Contains("lip") || name.StartsWith("jaw_", StringComparison.Ordinal)
                || name.StartsWith("mouth_", StringComparison.Ordinal) || name.StartsWith("tongue_", StringComparison.Ordinal)
                || name.StartsWith("chin_", StringComparison.Ordinal) || name.StartsWith("dimpler_", StringComparison.Ordinal)
                || name.StartsWith("cheek_puff_", StringComparison.Ordinal) || name.StartsWith("cheek_suck_", StringComparison.Ordinal);
        }
        public bool Monitoring => monitor && monitor.isPlaying;
        public float Level { get; private set; }
        public float MicDecibels { get; private set; } = -96;
        public float FaceFps { get; private set; }
        public float Jaw => face.GetBlendShapeWeight(jawIndex);
        public string MicDevice { get; private set; }
        public string VideoDevice { get; private set; }
        public bool SeeingFace => tracked && Tracking;
        public bool Calibrating => SeeingFace && input.Calibrating;
        public float EyeClosure => SeeingFace ? (face.GetBlendShapeWeight(leftEyeIndex) + face.GetBlendShapeWeight(rightEyeIndex)) * .5f : 0;
        public void CalibrateEyes()
        {
            if (!SeeingFace) { Show("请先正对镜头"); return; }
            input.Calibrate();
            Notice = null;
        }
        public string Resolution => cam && cam.width > 32 ? $"{cam.width} x {cam.height} / {cam.videoRotationAngle}°" : "等待画面";
        public string Sensitivity => gainIndex == 0 ? "标准" : gainIndex == 1 ? "高" : "低";
        int gainIndex, jawIndex, leftEyeIndex, rightEyeIndex, frameCount, lastPosition;
        float fpsStart, lastAudio;
        bool haveAudio;
        public string Notice { get; private set; }
        public string State => Notice ?? (Recording ? "正在聆听" : Speaking ? "正在朗读" : VoiceDialogue ? "智能对话" : photo ? "照片表情" : cam != null ? (tracked ? (Calibrating ? "请自然睁眼 / 校准中" : "正在跟踪") : Listening ? "未识别人脸 / 音量驱动" : "寻找人脸") : Demo ? "表情演示" : Listening ? "音量驱动" : "待机");
        FaceInput input;
        WebCamTexture cam;
        AudioClip mic;
        AudioSource monitor;
        float[] samples;
        bool photo, tracked, requesting;
        float lastFrame, frameDue, noticeUntil, micStart;
        string[] channels;
        Transform pivot;
        Vector3 rest;
        void Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.pixelLightCount = 3;
            monitor = gameObject.AddComponent<AudioSource>();
            monitor.loop = true;
            monitor.playOnAwake = false;
            pivot = face.transform.parent;
            rest = pivot.localPosition;
            var bind = new MaterialPropertyBlock();
            face.GetPropertyBlock(bind);
            bind.SetMatrix("_HeadAtRest", face.transform.localToWorldMatrix);
            bind.SetFloat("_NeckAnchor", 1);
            face.SetPropertyBlock(bind);
            channels = new string[heads[0].blendShapeCount];
            for (int i = 0; i < channels.Length; i++) channels[i] = heads[0].GetBlendShapeName(i);
            mouthChannels = Array.ConvertAll(channels, IsMouthChannel);
            jawIndex = heads[0].GetBlendShapeIndex("jaw_drop");
            leftEyeIndex = heads[0].GetBlendShapeIndex("eyes_closed_l");
            rightEyeIndex = heads[0].GetBlendShapeIndex("eyes_closed_r");
            gainIndex = Mathf.Clamp(PlayerPrefs.GetInt("gnm.gain"), 0, 2);
            SelectAvatar(PlayerPrefs.GetInt("gnm.avatar", 0));
            SelectStage(PlayerPrefs.GetInt("gnm.stage", 0));
            Look = GetComponent<PresenterLook>();
            if (Look) Look.Initialize(avatar);
            gameObject.AddComponent<StudioPanel>().Build(this);
#if UNITY_STANDALONE_WIN
            var args = Environment.GetCommandLineArgs();
            int n = Array.IndexOf(args, "--expression");
            if (n >= 0 && n + 1 < args.Length) LoadExpression(args[n + 1]);
#endif
        }
        public void SelectAvatar(int i)
        {
            avatar = Mathf.Clamp(i, 0, heads.Length - 1);
            face.sharedMesh = heads[avatar];
            if (Look) Look.Select(avatar);
            face.localBounds = new Bounds(new Vector3(0, .24f, 0), Vector3.one * .54f);
            PlayerPrefs.SetInt("gnm.avatar", avatar);
        }
        public void SelectStage(int i)
        {
            stage = Mathf.Clamp(i, 0, PortraitLibrary.Stages.Length - 1);
            var s = PortraitLibrary.Stages[stage];
            backdrop.material.SetColor("_Hue", s.Hue);
            backdrop.material.SetFloat("_Mode", stage);
            key.color = s.Key; edge.color = s.Edge;
            key.transform.rotation = Quaternion.Euler(24, stage == 1 ? -38 : 36, 0);
            edge.transform.rotation = Quaternion.Euler(5, stage == 1 ? 135 : -125, 0);
            PlayerPrefs.SetInt("gnm.stage", stage);
        }
        public void AdjustLight() { intensity = intensity >= 1.4f ? .65f : intensity + .4f; }
        public void ToggleDemo() { StopCamera(); if (!Demo) StopMic(); Demo = !Demo; }
        void Show(string s) { Notice = s; noticeUntil = Time.unscaledTime + 3; }
        public void ToggleCamera()
        {
            if (Tracking) StopCamera(); else { if (photo) StopCamera(); Permit(true); }
        }
        public void ToggleMic()
        {
            if (Recording) { Show("请先结束录音"); return; }
            if (Listening) StopMic(); else Permit(false);
        }
        public void CycleGain()
        {
            gainIndex = (gainIndex + 1) % 3;
            PlayerPrefs.SetInt("gnm.gain", gainIndex);
        }
        public void NextDevice(bool video)
        {
            if (requesting) return;
            if (video && !cam) { Show("请先开启摄像头"); return; }
            if (!video && !mic) { Show("请先开启麦克风"); return; }
            var names = video ? Array.ConvertAll(WebCamTexture.devices, d => d.name) : Microphone.devices;
            if (names.Length == 0) { if (video) StopCamera(); else StopMic(); Show("设备已断开"); return; }
            var current = video ? VideoDevice : MicDevice;
            var next = names[(Array.IndexOf(names, current) + 1) % names.Length];
            if (next == current) { Show("只有一个可用设备"); return; }
            if (video) StopCamera(); else StopMic();
            OpenDevice(video, next);
        }
        void Permit(bool video)
        {
            if (requesting) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            string p=video?Permission.Camera:Permission.Microphone;
            if(!Permission.HasUserAuthorizedPermission(p)){
                requesting=true;
                var c=new PermissionCallbacks();
                c.PermissionGranted+=_=>{requesting=false; if(this) OpenDevice(video);};
                c.PermissionDenied+=_=>{requesting=false; Show("未获授权，请检查系统权限");};
                c.PermissionDeniedAndDontAskAgain+=_=>{requesting=false;Show("请在系统设置中授权");};
                Permission.RequestUserPermission(p,c);return;
            }
#endif
            OpenDevice(video);
        }
        internal void ResumeTracking(string device)
        {
            if (!Tracking && !requesting && device != null) OpenDevice(true, device);
        }
        void OpenDevice(bool video, string selected = null)
        {
            Notice = null;
            try
            {
                if (video)
                {
                    var devices = WebCamTexture.devices;
                    if (devices.Length == 0) { Show("未找到摄像头"); return; }
                    int n = Array.FindIndex(devices, d => d.isFrontFacing);
                    VideoDevice = selected ?? devices[Math.Max(0, n)].name;
                    cam = new WebCamTexture(VideoDevice, 640, 480, 30);
                    input = new FaceInput(model.bytes);
                    cam.Play(); Demo = false; frameDue = fpsStart = lastFrame = Time.unscaledTime;
                }
                else
                {
                    var devices = Microphone.devices;
                    if (devices.Length == 0) { Show("未找到麦克风"); return; }
                    MicDevice = selected ?? devices[0];
                    Microphone.GetDeviceCaps(MicDevice, out int min, out int max);
                    int rate = max > 0 ? Mathf.Clamp(44100, min, max) : 44100;
                    mic = Microphone.Start(MicDevice, true, 23, rate);
                    if (!mic) { MicDevice = null; Show("麦克风不可用"); return; }
                    samples = new float[1024 * mic.channels];
                    lastPosition = -1; lastAudio = micStart = Time.unscaledTime;
                    if (photo) StopCamera();
                    Demo = false;
                }
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (video) StopCamera(); else StopMic();
                Show(video ? "摄像头或面捕初始化失败" : "麦克风启动失败");
            }
        }
        public void ToggleMonitor()
        {
            if (Recording) { Show("请先结束录音"); return; }
            if (!mic) { Show("请先开启麦克风"); return; }
            if (Monitoring) { monitor.Stop(); return; }
            int pos = Microphone.GetPosition(MicDevice);
            if (!haveAudio || pos < 0) { Show("等待麦克风就绪"); return; }
            monitor.clip = mic;
            monitor.timeSamples = (pos + mic.samples - mic.frequency / 9) % mic.samples;
            monitor.Play();
            Show("已开启原声监听，请佩戴耳机");
        }
        void LoadExpression(string path)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(path))) throw new ArgumentException("JPEG / PNG");
                input = new FaceInput(model.bytes);
                photo = tracked = input.Detect(tex.GetPixels32(), tex.width, tex.height, false, 0);
                if (!photo) { StopCamera(); Show("未识别到人脸"); }
                else Debug.Log($"Expression loaded: jaw={input.Weight("jaw_drop"):F3}, smile={input.Weight("lip_corner_puller_l"):F3}");
            }
            catch (Exception ex) { Debug.LogException(ex); StopCamera(); Show("照片载入失败"); }
            finally { Destroy(tex); }
        }
        void ReadMicrophone(float t)
        {
            int pos = Microphone.GetPosition(MicDevice);
            if (pos < 0 || pos == lastPosition || (!haveAudio && pos == 0))
            {
                if (t - lastAudio > .25f) { Level = 0; MicDecibels = -96; }
                if (t - lastAudio > 4) { StopMic(); Show("麦克风无输入，请检查设备"); }
                return;
            }
            lastPosition = pos;
            if (!haveAudio && pos < 1024 && t - micStart < .2f) return;
            if (!mic.GetData(samples, (pos + mic.samples - 1024) % mic.samples))
            {
                StopMic(); Show("麦克风读取失败"); return;
            }
            haveAudio = true;
            lastAudio = t;
            float sum = 0;
            foreach (float v in samples) sum += v * v;
            float rms = Mathf.Sqrt(sum / samples.Length);
            MicDecibels = Mathf.Max(-96, 20 * Mathf.Log10(Mathf.Max(1e-6f, rms)));
            float gain = gainIndex == 0 ? 1f : gainIndex == 1 ? 3f : .45f;
            Level = Mathf.Clamp01((rms * gain - .008f) * 11);
        }
        AudioSource speech;
        readonly float[] waveform = new float[512];
        public bool Speaking => speech && speech.isPlaying;
        public void Silence()
        {
            if (!speech) return;
            speech.Stop();
            if (speech.clip) Destroy(speech.clip);
            speech.clip = null;
        }
        public void Speak(string encoded, int rate)
        {
            var pcm = Convert.FromBase64String(encoded);
            if (pcm.Length < 2 || pcm.Length % 2 != 0) throw new InvalidDataException("Invalid PCM");
            var values = new float[pcm.Length / 2];
            for (int i = 0; i < values.Length; i++)
                values[i] = (short)(pcm[2 * i] | (pcm[2 * i + 1] << 8)) / 32768f;
            Silence();
            if (!speech) speech = gameObject.AddComponent<AudioSource>();
            if (Monitoring) monitor.Stop();
            speech.clip = AudioClip.Create("Reply", values.Length, 1, rate > 0 ? rate : 16000, false);
            speech.spatialBlend = 0;
            speech.playOnAwake = false;
            if (!speech.clip.SetData(values, 0)) throw new InvalidDataException("Cannot load speech audio");
            speech.Play();
            Debug.Log($"Prism voice: {speech.clip.frequency} Hz, {speech.clip.length:F2}s, playing={speech.isPlaying}");
        }
        float replyAt = -5;
        public void Acknowledge()
        {
            if (!Tracking && !Listening && !Demo && !photo) replyAt = Time.unscaledTime;
        }
        void Update()
        {
            float t = Time.unscaledTime;
            if (t > noticeUntil) Notice = null;
            key.intensity = intensity;
            if (cam && t >= frameDue && cam.didUpdateThisFrame && cam.width > 32)
            {
                try
                {
                    tracked = input.Track(cam);
                    receivedFrame = true;
                    lastFrame = t; frameDue = t + .030f;
                    frameCount++;
                    if (t - fpsStart >= 1)
                    {
                        FaceFps = frameCount / (t - fpsStart);
                        fpsStart = t; frameCount = 0;
                    }
                }
                catch (Exception ex) { Debug.LogException(ex); StopCamera(); Show("面捕已停止"); }
            }
            if (cam && t - lastFrame > .45f) { tracked = false; FaceFps = 0; }
            if (cam && t - lastFrame > 8) { StopCamera(); Show("摄像头无画面，请检查权限"); }
            if (mic)
            {
                try { ReadMicrophone(t); }
                catch (Exception ex) { Debug.LogException(ex); StopMic(); Show("麦克风已断开"); }
            }
            float blend = 1 - Mathf.Exp(-22 * Time.unscaledDeltaTime);
            float blink = Mathf.Clamp01(1 - Mathf.Abs(t % 4.13f - 2.2f) * 10);
            float jaw = Demo ? .48f * Mathf.Pow(Mathf.Sin(t * 6.5f), 2) : Level * .7f;
            bool speaking = Speaking;
            if (speaking)
            {
                speech.GetOutputData(waveform, 0);
                float power = 0;
                foreach (float sample in waveform) power += sample * sample;
                jaw = Mathf.Min(.75f, Mathf.Sqrt(power / waveform.Length) * 4.5f);
            }
            for (int i = 0; i < channels.Length; i++)
            {
                string ch = channels[i];
                float target = 0;
                // During a conversation only the avatar's own playback may animate its mouth.
                if ((VoiceDialogue || Recording || speaking) && mouthChannels[i])
                {
                    if (speaking && i == jawIndex) target = jaw;
                }
                else if (tracked) target = input.Weight(ch);
                else if (ch == "jaw_drop") target = jaw;
                else if (ch == "eyes_closed_l" || ch == "eyes_closed_r") target = blink;
                else if (ch == "lip_corner_puller_l" || ch == "lip_corner_puller_r") target = Demo ? .25f + .21f * Mathf.Sin(t * 2) : .09f;
                else if (Demo && (ch == "lip_pucker_l" || ch == "lip_pucker_r")) target = .46f * Mathf.Max(0, Mathf.Sin(t * 3));
                float cur = face.GetBlendShapeWeight(i);
                if (cur != 0 || target != 0)
                {
                    float w = Mathf.Lerp(cur, Mathf.Clamp01(target) * 100, tracked && (ch == "eyes_closed_l" || ch == "eyes_closed_r") ? Mathf.Min(1, blend * 1.6f) : blend);
                    face.SetBlendShapeWeight(i, w < .01f ? 0 : w);
                }
            }
            var angles = tracked ? input.Pose : new Vector3(Mathf.Sin(t) * 1.3f, Mathf.Sin(t * .67f) * (Demo ? 13 : 4), 0);
            if (!Tracking && !Listening && !Demo && !photo && t - replyAt < .8f)
                angles.x += 6 * Mathf.Sin((t - replyAt) * Mathf.PI / .8f);
            angles.x = Mathf.Clamp(angles.x, -16, 13);
            angles.z = Mathf.Clamp(angles.z, -22, 22);
            pivot.localRotation = Quaternion.Slerp(pivot.localRotation, Quaternion.Euler(angles), blend * .56f);
            pivot.localPosition = rest + Vector3.up * (.0013f * Mathf.Sin(t * 1.7f));
        }
        AudioClip voiceInput;
        int voiceStart;
        float voiceTime;
        bool borrowed;
        public bool Recording => voiceInput && mic == voiceInput;
        public bool Requesting => requesting;
        public void BeginVoice(bool openedHere)
        {
            if (!mic) return;
            if (Monitoring) monitor.Stop();
            voiceInput = mic;
            voiceStart = Mathf.Max(0, Microphone.GetPosition(MicDevice));
            voiceTime = Time.unscaledTime;
            borrowed = openedHere;
        }
        public string EndVoice(bool discard)
        {
            if (!Recording) return null;
            voiceInput = null;
            try
            {
                int end = Microphone.GetPosition(MicDevice);
                if (discard || end < 0 || Time.unscaledTime - voiceTime > 22) return null;
                int frames = (end - voiceStart + mic.samples) % mic.samples;
                if (frames < mic.frequency / 3 || frames > mic.frequency * 21) return null;
                int channels = mic.channels;
                var raw = new float[frames * channels];
                if (!mic.GetData(raw, voiceStart)) return null;
                int n = (int)((long)frames * 16000 / mic.frequency);
                var bytes = new byte[n * 2];
                for (int i = 0; i < n; i++)
                {
                    int start = (int)((long)i * mic.frequency / 16000);
                    int stop = Math.Min(frames, Math.Max(start + 1, (int)((long)(i + 1) * mic.frequency / 16000)));
                    float sum = 0;
                    for (int j = start * channels; j < stop * channels; j++) sum += raw[j];
                    short pcm = (short)(Mathf.Clamp(sum / ((stop - start) * channels), -1, 1) * 32767);
                    bytes[2 * i] = (byte)pcm;
                    bytes[2 * i + 1] = (byte)(pcm >> 8);
                }
                return Convert.ToBase64String(bytes);
            }
            finally { if (borrowed) StopMic(); }
        }
        void StopMic()
        {
            voiceInput = null;
            if (monitor) { monitor.Stop(); monitor.clip = null; }
            if (mic) { if (Array.IndexOf(Microphone.devices, MicDevice) >= 0) Microphone.End(MicDevice); Destroy(mic); mic = null; }
            MicDevice = null; MicDecibels = -96; haveAudio = false; samples = null;
            Level = 0;
        }
        void StopCamera()
        {
            if (cam) { cam.Stop(); Destroy(cam); cam = null; }
            receivedFrame = false;
            VideoDevice = null; frameCount = 0; FaceFps = 0;
            photo = tracked = false;
            input?.Dispose(); input = null;
        }
        void OnApplicationPause(bool paused)
        {
#if !UNITY_STANDALONE_WIN
            if(paused)Silence();
#endif
            if (paused && !requesting) { StopMic(); if (!photo) StopCamera(); }
        }
        void OnDisable() { Silence(); StopMic(); StopCamera(); }
    }
}

