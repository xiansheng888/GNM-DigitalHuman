#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DigitalHuman
{
    // One lazy, CPU-only whisper.cpp context. The callers run on worker threads.
    internal sealed class WindowsSpeech : IDisposable
    {
        readonly object gate = new object();
        readonly string dllPath, modelPath;
        IntPtr library, context;
        Decode decode;
        Close close;
        bool disposed;

        public WindowsSpeech(string nativeFolder, string modelFolder)
        {
            dllPath = Path.Combine(nativeFolder, "PrismWhisper.dll");
            modelPath = Path.Combine(modelFolder, "ggml-small-q5_1.bin");
        }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
        static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
        [DllImport("kernel32.dll")] static extern bool IsProcessorFeaturePresent(uint feature);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate IntPtr Open(byte[] model);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Decode(IntPtr ctx, byte[] pcm, int samples, [Out] byte[] utf8, int size);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate void Close(IntPtr ctx);

        T Function<T>(string name) where T : Delegate
        {
            IntPtr entry = GetProcAddress(library, name);
            if (entry == IntPtr.Zero) throw new EntryPointNotFoundException(name);
            return Marshal.GetDelegateForFunctionPointer<T>(entry);
        }

        void Load()
        {
            if (context != IntPtr.Zero) return;
            if (!IsProcessorFeaturePresent(40))
                throw new InvalidOperationException("本机识别需要支持 AVX2 的 Windows 电脑");
            if (!File.Exists(modelPath) || !File.Exists(dllPath))
                throw new InvalidOperationException("缺少本机识别模型或组件，请检查语音目录");
            // Search only the DLL directory and System32 for native dependencies.
            library = LoadLibraryExW(dllPath, IntPtr.Zero, 0x100 | 0x800);
            if (library == IntPtr.Zero) throw new DllNotFoundException();
            try
            {
                decode = Function<Decode>("prism_recognize");
                close = Function<Close>("prism_close");
                context = Function<Open>("prism_open")(Encoding.UTF8.GetBytes(modelPath + "\0"));
                if (context == IntPtr.Zero) throw new InvalidOperationException("语音模型加载失败");
            }
            catch { FreeLibrary(library); library = IntPtr.Zero; throw; }
        }

        public string Recognize(byte[] pcm)
        {
            if (pcm == null || pcm.Length < 9600 || pcm.Length > 672000 || (pcm.Length & 1) != 0)
                throw new InvalidOperationException("请录制 1 到 20 秒语音");
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException(nameof(WindowsSpeech));
                Load();
                var bytes = new byte[8192];
                int count = decode(context, pcm, pcm.Length / 2, bytes, bytes.Length);
                if (count == -2) throw new InvalidOperationException("音量太低，请靠近麦克风");
                if (count < 0) throw new InvalidOperationException("语音识别失败，请重试");
                string text = Encoding.UTF8.GetString(bytes, 0, count).Trim();
                if (text.Length == 0) throw new InvalidOperationException("未识别到语音，请再说一次");
                return text.Length > 500 ? text.Substring(0, 500) : text;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                disposed = true;
                if (context != IntPtr.Zero) close(context);
                if (library != IntPtr.Zero) FreeLibrary(library);
                context = library = IntPtr.Zero;
            }
        }
    }
}
#endif
