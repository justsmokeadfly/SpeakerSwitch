using System;
using System.Runtime.InteropServices;
using System.Text;

namespace SpeakerSwitch
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessionManager
    {
        void GetAudioSessionControl();
        void GetSimpleAudioVolume();
        void GetSessionEnumerator(out ISessions sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions
    {
        void GetCount(out int n);
        void GetSession(int i, out ISession s);
    }

    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession { void GetState(out int n); }

    static class Probe
    {
        public static int Active(string id)
        {
            var devices = (IDevices)new MMDeviceEnumerator();
            IDevice device = null;
            object mgr = null;
            ISessions sessions = null;
            try
            {
                devices.GetDevice(id, out device);
                var iid = typeof(ISessionManager).GUID;
                device.Activate(ref iid, 23, IntPtr.Zero, out mgr);
                ((ISessionManager)mgr).GetSessionEnumerator(out sessions);
                int n, count = 0;
                sessions.GetCount(out n);
                for (int i = 0; i < n; ++i)
                {
                    ISession s;
                    sessions.GetSession(i, out s);
                    try
                    {
                        int state;
                        s.GetState(out state);
                        if (state == 1) count++;
                    }
                    finally { Marshal.ReleaseComObject(s); }
                }
                return count;
            }
            finally
            {
                if (sessions != null) Marshal.ReleaseComObject(sessions);
                if (mgr != null) Marshal.ReleaseComObject(mgr);
                if (device != null) Marshal.ReleaseComObject(device);
                Marshal.ReleaseComObject(devices);
            }
        }

        [STAThread]
        public static int Main()
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            try
            {
                Console.WriteLine("Wave size = " + Marshal.SizeOf(typeof(Wave)));
                using (var audio = new Audio())
                {
                    Console.WriteLine("Default multimedia = " + audio.Resolve(null) + ", console = " + audio.Resolve(null, 0));
                    foreach (var d in audio.Outputs())
                    {
                        Console.WriteLine("{0}   {1}", d.Name, d.Id);
                        Wave current = audio.Format(d.Id);
                        Console.WriteLine("Device = " + current);
                        Console.WriteLine("Mix    = " + audio.Mix(d.Id));
                        Console.WriteLine("Physical = {0:X}  FullRange = {1:X}", audio.Speakers(d.Id, 3), audio.Speakers(d.Id, 6));
                        foreach (var mask in new uint[] {Wave.Stereo, Wave.Side, Wave.Rear})
                            Console.WriteLine("Support 0x{0:X} = 0x{1:X8}", mask, audio.Support(d.Id, current.Change(mask)));
                        Console.WriteLine("Active sessions = " + Active(d.Id));
                    }
                }
                return 0;
            }
            catch (Exception e) { Console.WriteLine(e); return 1; }
        }
    }
}
