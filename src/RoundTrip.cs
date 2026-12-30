using System;
using System.Linq;
using System.Text;
using System.Threading;

namespace SpeakerSwitch
{
    // Integration test. Requires an explicit, unique device name and idle sessions.
    static class RoundTrip
    {
#if !TEST
#error Compile this test with /define:TEST
#endif
        static void SetFormat(Audio audio, Output output, ushort depth, uint frequency)
        {
            var before = State.Read(audio, output.Id);
            var expected = new Report { Output = output, Format = before.Format };
            Switch.SetQualityOn(audio, output, depth, frequency, expected);
            Thread.Sleep(150);
            var actual = State.Read(audio, output.Id);
            Print(audio, output.Id);
            if (actual.Format.ValidBits != depth || actual.Format.Rate != frequency ||
                actual.Format.Mask != before.Format.Mask || actual.Format.Channels != before.Format.Channels ||
                actual.Physical != before.Physical || actual.Full != before.Full || !actual.Matches(audio, output.Id))
                throw new Exception("Format change failed or affected the speaker layout");
        }
        static void Print(Audio audio, string id)
        {
            State actual = State.Read(audio, id);
            Console.WriteLine("Device = {0} \nPhysical 0x{1:X} Full 0x{2:X} \nMix = {3}", actual.Format, actual.Physical, actual.Full, audio.Mix(id));
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if ((args.Length != 1 && args.Length != 3) || args[0].Length < 4) return 2;
            ushort depth = 0;
            uint frequency = 0;
            if (args.Length == 3 && (!ushort.TryParse(args[1], out depth) || !uint.TryParse(args[2], out frequency))) return 2;
            try
            {
                using (var audio = new Audio())
                {
                    var target = audio.Outputs().Single(o => o.Name.Contains(args[0]));
                    string id = target.Id;
                    Console.WriteLine(target.Name);
                    var initial = State.Read(audio, id);
                    Print(audio, id);
                    if (Probe.Active(id) != 0) { Console.WriteLine("Skipped: playing"); return 3; }
                    if (!initial.Matches(audio, id)) throw new Exception("Unstable initial state");
                    try
                    {
                        if (args.Length == 3) SetFormat(audio, target, depth, frequency);
                        var first = Switch.RunOn(audio, target, null);
                        Thread.Sleep(350);
                        Print(audio, id);
                        if (audio.Format(id).Surround == initial.Format.Surround || !first.Format.Equals(audio.Format(id))) throw new Exception("Wrong destination");
                        if (args.Length == 3)
                        {
                            if (first.Format.ValidBits != depth || first.Format.Rate != frequency) throw new Exception("Format lost while changing channels");
                            SetFormat(audio, target, initial.Format.ValidBits, initial.Format.Rate);
                        }
                        Switch.RunOn(audio, target, null);
                        Thread.Sleep(350);
                        Print(audio, id);
                        if (!initial.Matches(audio, id)) throw new Exception("Original state not restored by toggle");
                    }
                    finally
                    {
                        bool same;
                        try { same = initial.Matches(audio, id); }
                        catch { same = false; }
                        if (!same)
                        {
                            Console.WriteLine("Restoring initial state");
                            initial.Apply(audio, id);
                        }
                    }
                    if (!initial.Matches(audio, id)) throw new Exception("Restoration failed");
                    Console.WriteLine("OK. Original settings verified.");
                }
                return 0;
            }
            catch (Exception e) { Console.WriteLine(e); return 1; }
        }
    }
}
