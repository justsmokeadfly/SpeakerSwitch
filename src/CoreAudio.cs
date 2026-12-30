using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace SpeakerSwitch
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices
    {
        void EnumAudioEndpoints(int flow, uint mask, out IDeviceList devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceList
    {
        void GetCount(out uint n);
        void Item(uint n, out IDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate(ref Guid iid, uint clsCtx, IntPtr param, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
        void OpenPropertyStore(uint mode, out IStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out uint state);
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore
    {
        void GetCount();
        void GetAt();
        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize();
        void GetBufferSize();
        void GetStreamLatency();
        void GetCurrentPadding();
        [PreserveSig] int IsFormatSupported(int mode, ref Wave format, IntPtr closest);
        void GetMixFormat(out IntPtr format);
    }

    // Audio policy COM client on Windows 10/11. Unused slots preserve the vtable order.
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    class PolicyClient { }

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicy
    {
        void GetMixFormat();
        void GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int factoryDefault, out IntPtr format);
        void ResetDeviceFormat();
        void SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, ref Wave format, IntPtr mix);
        void GetProcessingPeriod();
        void SetProcessingPeriod();
        void GetShareMode();
        void SetShareMode();
        void GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fx, ref PropertyKey key, out PropVariant value);
        void SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, int fx, ref PropertyKey key, ref PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct PropertyKey
    {
        public Guid Group;
        public int Number;
        public PropertyKey(string group, int n) { Group = new Guid(group); Number = n; }
        public static PropertyKey Speaker(int n) { return new PropertyKey("1DA5D803-D492-4EDD-8C23-E0C0FFEE7F0E", n); }
    }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct PropVariant : IDisposable
    {
        [FieldOffset(0)] public ushort Type;
        [FieldOffset(8)] public IntPtr Pointer;
        [FieldOffset(8)] public uint Number;
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant pv);
        public void Dispose() { PropVariantClear(ref this); }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Wave
    {
        public ushort Tag, Channels;
        public uint Rate, BytesPerSecond;
        public ushort Alignment, Bits, Extra, ValidBits;
        public uint Mask;
        public Guid Encoding;
        public const uint Stereo = 3, Side = 0x60F, Rear = 0x3F;
        public static readonly Guid Pcm = new Guid("00000001-0000-0010-8000-00AA00389B71");

        public static Wave Read(IntPtr ptr)
        {
            try
            {
                if (ptr == IntPtr.Zero || (ushort)Marshal.ReadInt16(ptr) != 0xFFFE || Marshal.ReadInt16(ptr, 16) != 22)
                    throw new InvalidOperationException(Ui.NotExtended);
                return (Wave)Marshal.PtrToStructure(ptr, typeof(Wave));
            }
            finally { Marshal.FreeCoTaskMem(ptr); }
        }

        public bool Surround { get { return Channels == 6 && (Mask == Side || Mask == Rear); } }
        public bool Two { get { return Channels == 2 && (Mask == 0 || Mask == Stereo); } }
        public string Mode { get { return Surround ? "5.1" : Two ? "2.0" : Channels + (Ui.Russian ? " кан." : " ch"); } }
        public string Quality { get { return Ui.Quality(ValidBits, Rate); } }
        public bool CanConfigure { get { return Encoding == Pcm && (Two || Surround); } }

        public Wave WithQuality(ushort depth, uint frequency, ushort container)
        {
            if (!CanConfigure) throw new InvalidOperationException(Ui.UsePcm);
            if (depth == 0 || depth > container || container % 8 != 0 || frequency == 0)
                throw new ArgumentOutOfRangeException("depth");
            Wave changed = this;
            changed.Rate = frequency;
            changed.ValidBits = depth;
            changed.Bits = container;
            changed.Alignment = checked((ushort)(Channels * (container / 8)));
            changed.BytesPerSecond = checked(frequency * changed.Alignment);
            return changed;
        }
        public Wave Change(uint target)
        {
            if (target != Stereo && target != Side && target != Rear)
                throw new ArgumentOutOfRangeException("target");
            if (Encoding != Pcm || (!Two && !Surround) || Bits == 0 || Bits % 8 != 0)
                throw new InvalidOperationException(Ui.UsePcm);
            Wave changed = this;
            changed.Mask = target;
            changed.Channels = (ushort)(target == Stereo ? 2 : 6);
            changed.Alignment = checked((ushort)(changed.Channels * (Bits / 8)));
            changed.BytesPerSecond = checked(Rate * changed.Alignment);
            return changed;
        }
        public override string ToString()
        {
            return String.Format("{0} ch, {1} Hz, {2}/{3} bits, mask 0x{4:X}, type {5}", Channels, Rate, ValidBits, Bits, Mask, Encoding);
        }
    }

    sealed class Output
    {
        public string Id, Name;
        public override string ToString() { return Name; }
    }

    sealed class Audio : IDisposable
    {
        readonly IDevices devices = (IDevices)new MMDeviceEnumerator();
        readonly IPolicy policy = (IPolicy)new PolicyClient();
        public void Dispose()
        {
            Marshal.ReleaseComObject(policy);
            Marshal.ReleaseComObject(devices);
        }

        static string ReadText(IStore store, PropertyKey key)
        {
            PropVariant value;
            store.GetValue(ref key, out value);
            using (value) return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null;
        }

        static readonly PropertyKey NameKey = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 14);

        static Output Describe(IDevice device)
        {
            string id;
            device.GetId(out id);
            IStore store;
            device.OpenPropertyStore(0, out store);
            try
            {
                return new Output { Id = id, Name = ReadText(store, NameKey) ?? id };
            }
            finally { Marshal.ReleaseComObject(store); }
        }

        public List<Output> Outputs()
        {
            var outputs = new List<Output>();
            IDeviceList list;
            devices.EnumAudioEndpoints(0, 1, out list);
            try
            {
                uint n;
                list.GetCount(out n);
                for (uint i = 0; i < n; ++i)
                {
                    IDevice d;
                    list.Item(i, out d);
                    try { outputs.Add(Describe(d)); }
                    finally { Marshal.ReleaseComObject(d); }
                }
                return outputs;
            }
            finally { Marshal.ReleaseComObject(list); }
        }

        // Windows can assign a new endpoint ID to a reconnected HDMI receiver.
        // Only accept a unique match on the same adapter and device container.
        string DisplayIdentity(string id, bool disconnected)
        {
            IDevice device = null;
            IStore store = null;
            try
            {
                devices.GetDevice(id, out device);
                uint state;
                device.GetState(out state);
                if (disconnected ? (state != 4 && state != 8) : state != 1) return null;
                device.OpenPropertyStore(0, out store);
                var form = PropertyKey.Speaker(0);
                PropVariant value;
                store.GetValue(ref form, out value);
                using (value)
                    if (value.Type != 19 || value.Number != 9) return null; // DigitalAudioDisplayDevice

                var key = new PropertyKey("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C", 2);
                store.GetValue(ref key, out value);
                Guid container;
                using (value)
                {
                    if (value.Type != 72 || value.Pointer == IntPtr.Zero) return null;
                    container = (Guid)Marshal.PtrToStructure(value.Pointer, typeof(Guid));
                    if (container == Guid.Empty) return null;
                }
                string adapter = ReadText(store, new PropertyKey("B3F8FA53-0004-438E-9003-51A46E139BFC", 2));
                string name = ReadText(store, NameKey);
                if (String.IsNullOrEmpty(adapter) || String.IsNullOrEmpty(name)) return null;
                return container + "|" + adapter + "|" + name;
            }
            catch (COMException) { return null; }
            catch (ArgumentException) { return null; } // Persisted ID is no longer valid.
            finally
            {
                if (store != null) Marshal.ReleaseComObject(store);
                if (device != null) Marshal.ReleaseComObject(device);
            }
        }

        Output ReconnectedDisplay(string id, List<Output> active)
        {
            string identity = DisplayIdentity(id, true);
            if (identity == null) return null;
            Output match = null;
            foreach (var output in active)
            {
                if (DisplayIdentity(output.Id, false) != identity) continue;
                if (match != null) return null;
                match = output;
            }
            return match;
        }

        public Output Resolve(string id, int role = 1)
        {
            if (!String.IsNullOrEmpty(id))
            {
                var active = Outputs();
                foreach (Output output in active)
                    if (String.Equals(output.Id, id, StringComparison.OrdinalIgnoreCase)) return output;
                var reconnected = ReconnectedDisplay(id, active);
                if (reconnected != null) return reconnected;
                throw new InvalidOperationException(Ui.Disconnected);
            }
            IDevice d;
            devices.GetDefaultAudioEndpoint(0, role, out d);
            try { return Describe(d); }
            finally { Marshal.ReleaseComObject(d); }
        }

        public T WithClient<T>(string id, Func<IAudioClient, T> action)
        {
            IDevice d;
            devices.GetDevice(id, out d);
            try
            {
                var iid = typeof(IAudioClient).GUID;
                object obj;
                d.Activate(ref iid, 23, IntPtr.Zero, out obj);
                try { return action((IAudioClient)obj); }
                finally { Marshal.ReleaseComObject(obj); }
            }
            finally { Marshal.ReleaseComObject(d); }
        }
        public int Support(string id, Wave candidate)
        {
            return WithClient(id, client => client.IsFormatSupported(1, ref candidate, IntPtr.Zero));
        }

        // A 24-bit signal can occupy 3 or 4 bytes per sample. Keep the current
        // packing where possible and show each precision/rate pair just once.
        static Wave? FindFormat(IAudioClient client, Wave source, ushort depth, uint frequency)
        {
            if (!source.CanConfigure) throw new InvalidOperationException(Ui.UsePcm);
            if (source.ValidBits == depth && source.Rate == frequency) return source;
            if (depth != 16 && depth != 24 && depth != 32) return null;
            if (frequency < 8000 || frequency > 768000) return null;
            ushort primary = depth == 24 ? (ushort)32 : depth;
            if (source.ValidBits == depth) primary = source.Bits;
            ushort alternate = primary == 32 ? depth : (ushort)32;
            for (int pass = 0; pass < 2; ++pass)
            {
                Wave candidate = source.WithQuality(depth, frequency, pass == 0 ? primary : alternate);
                int hr = client.IsFormatSupported(1, ref candidate, IntPtr.Zero);
                if (hr == 0) return candidate;
                if (hr != unchecked((int)0x88890008) && hr != unchecked((int)0x80070057) && hr != 1)
                    throw new COMException(Ui.CheckFailed, hr);
                if (primary == alternate) break;
            }
            return null;
        }

        public Wave ChooseFormat(string id, Wave source, ushort depth, uint frequency)
        {
            var candidate = WithClient(id, client => FindFormat(client, source, depth, frequency));
            if (!candidate.HasValue) throw new InvalidOperationException(Ui.NoFormat(depth, frequency));
            return candidate.Value;
        }

        static readonly uint[] Rates = { 8000, 11025, 12000, 16000, 22050, 24000, 32000,
            44100, 48000, 64000, 88200, 96000, 128000, 176400, 192000, 352800, 384000, 705600, 768000 };

        public List<Wave> Formats(string id, Wave source)
        {
            return WithClient(id, delegate(IAudioClient client)
            {
                var result = new List<Wave>();
                var rates = new SortedSet<uint>(Rates) { source.Rate };
                var depths = new SortedSet<ushort> { 16, 24, 32, source.ValidBits };
                foreach (ushort depth in depths)
                    foreach (uint rate in rates)
                    {
                        Wave? candidate = FindFormat(client, source, depth, rate);
                        if (candidate.HasValue) result.Add(candidate.Value);
                    }
                return result;
            });
        }
        public Wave Mix(string id)
        {
            return WithClient(id, delegate(IAudioClient client)
            {
                IntPtr ptr;
                client.GetMixFormat(out ptr);
                return Wave.Read(ptr);
            });
        }
        public Wave Format(string id)
        {
            IntPtr ptr;
            policy.GetDeviceFormat(id, 0, out ptr);
            return Wave.Read(ptr);
        }
        public uint? Speakers(string id, int property)
        {
            var key = PropertyKey.Speaker(property);
            PropVariant value;
            policy.GetPropertyValue(id, 0, ref key, out value);
            using (value)
            {
                if (value.Type == 0) return null;
                if (value.Type != 19 && value.Type != 3) throw new InvalidOperationException(Ui.UnknownProperty);
                return value.Number;
            }
        }
        public void SetFormat(string id, Wave format)
        {
            policy.SetDeviceFormat(id, ref format, IntPtr.Zero);
        }
        public void SetSpeakers(string id, int property, uint mask)
        {
            var key = PropertyKey.Speaker(property);
            var value = new PropVariant { Type = 19, Number = mask };
            policy.SetPropertyValue(id, 0, ref key, ref value);
        }
    }
}
