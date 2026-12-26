#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;

namespace DigitalHuman
{
    // Native Windows SAPI 5. Keep the output in memory for Unity's AudioSource and lip sync.
    internal static class WindowsNarrator
    {
        static readonly object gate = new object();
        [StructLayout(LayoutKind.Sequential, Pack=2)]
        struct WaveFormat
        {
            public ushort format, channels;
            public uint sampleRate, bytesPerSecond;
            public ushort blockAlign, bits, extra;
        }
        [DllImport("ole32.dll")] static extern int CoInitializeEx(IntPtr reserved, uint mode);
        [DllImport("ole32.dll")] static extern void CoUninitialize();
        [DllImport("ole32.dll")] static extern int CoCreateInstance(ref Guid cls, IntPtr outer, uint scope, ref Guid iid, out IntPtr value);
        [DllImport("ole32.dll")] static extern int CreateStreamOnHGlobal(IntPtr memory, int autoFree, out IntPtr stream);

        // Unity Mono does not require a COM interop assembly. Slots below follow Windows SDK sapi.h.
        delegate uint Release(IntPtr self);
        delegate int SetId(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string id, int create);
        delegate int Enumerate(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string required,
                               [MarshalAs(UnmanagedType.LPWStr)] string preferred, out IntPtr tokens);
        delegate int Next(IntPtr self, uint count, out IntPtr token, out uint fetched);
        delegate int SetVoice(IntPtr self, IntPtr token);
        delegate int SetOutput(IntPtr self, IntPtr stream, int allowFormatChange);
        delegate int SetBaseStream(IntPtr self, IntPtr stream, ref Guid formatId, ref WaveFormat format);
        delegate int Speak(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string text, uint flags, IntPtr streamNumber);
        delegate int Seek(IntPtr self, long offset, uint origin, out long position);
        delegate int Read(IntPtr self, [Out] byte[] destination, uint length, out uint read);

        static T Slot<T>(IntPtr self, int index) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), index * IntPtr.Size));

        static void Check(int hr)
        {
            if (hr < 0) throw new COMException("Windows speech", hr);
        }

        static IntPtr Create(string classId, string interfaceId)
        {
            var cls = new Guid(classId);
            var iid = new Guid(interfaceId);
            Check(CoCreateInstance(ref cls, IntPtr.Zero, 1, ref iid, out IntPtr value));
            return value;
        }

        static void Free(IntPtr obj)
        {
            if (obj != IntPtr.Zero) Slot<Release>(obj, 2)(obj);
        }

        public static byte[] Synthesize(string text)
        {
            lock (gate)
            {
                int hr = CoInitializeEx(IntPtr.Zero, 0);
                // A worker may already belong to a different COM apartment.
                if (hr != unchecked((int)0x80010106)) Check(hr);
                IntPtr category = IntPtr.Zero, tokens = IntPtr.Zero, token = IntPtr.Zero;
                IntPtr voice = IntPtr.Zero, stream = IntPtr.Zero, memory = IntPtr.Zero;
                try
                {
                    category = Create("A910187F-0C7A-45AC-92CC-59EDAFB77B53","2D3D3845-39AF-4850-BBF9-40B49780011D");
                    Check(Slot<SetId>(category, 15)(category, @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices", 0));
                    Check(Slot<Enumerate>(category, 18)(category, "Language=804", "Gender=Female", out tokens));
                    Check(Slot<Next>(tokens, 3)(tokens, 1, out token, out uint fetched));
                    if (fetched == 0 || token == IntPtr.Zero)
                        throw new InvalidOperationException("请安装 Windows 简体中文桌面语音包");

                    voice = Create("96749377-3391-11D2-9EE3-00C04F797396","6C44DF74-72B9-4992-A1EC-EF996E0422D4");
                    Check(Slot<SetVoice>(voice, 18)(voice, token));
                    stream = Create("715D9C59-4442-11D2-9605-00C04F8EE628","12E3CCA9-7518-44C5-A5E7-BA5A79CB929E");
                    Check(CreateStreamOnHGlobal(IntPtr.Zero, 1, out memory));
                    var wave = new WaveFormat { format=1, channels=1, sampleRate=16000, bytesPerSecond=32000, blockAlign=2, bits=16 };
                    var waveId = new Guid("C31ADBAE-527F-4FF5-A230-F62BB61FF70C");
                    Check(Slot<SetBaseStream>(stream, 15)(stream, memory, ref waveId, ref wave));
                    Check(Slot<SetOutput>(voice, 13)(voice, stream, 0));
                    // Synchronous on this worker. Treat even markup in model output as plain text.
                    Check(Slot<Speak>(voice, 20)(voice, text, 16, IntPtr.Zero));
                    var seek = Slot<Seek>(memory, 5);
                    Check(seek(memory, 0, 2, out long size));
                    if (size < 2 || size > 16000 * 2 * 300 || size % 2 != 0)
                        throw new InvalidOperationException("未生成有效的中文语音");
                    Check(seek(memory, 0, 0, out _));
                    var pcm = new byte[(int)size];
                    Check(Slot<Read>(memory, 3)(memory, pcm, (uint)size, out uint read));
                    if (read != size) throw new InvalidOperationException("语音读取未完成，请重试");
                    return pcm;
                }
                finally
                {
                    Free(voice); Free(stream); Free(memory);
                    Free(token); Free(tokens); Free(category);
                    if (hr >= 0) CoUninitialize();
                }
            }
        }
    }
}
#endif
