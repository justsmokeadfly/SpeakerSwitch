using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace SpeakerSwitch
{
    static class Settings
    {
#if TEST
        internal static readonly string Folder = Path.Combine(Path.GetTempPath(), "SpeakerSwitchTests-" + Guid.NewGuid().ToString("N"));
#else
        static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SpeakerSwitch");
#endif
        static string Read(string name)
        {
            string path = Path.Combine(Folder, name);
            return File.Exists(path) ? File.ReadAllText(path).Trim() : "";
        }
        static void Save(string name, string text)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, name), text);
        }
        public static string Device
        {
            get { return Read("output.txt"); }
            set { Save("output.txt", value); }
        }
        public static bool PauseKey
        {
            get { return Read("pause.txt") == "1"; }
            set { Save("pause.txt", value ? "1" : "0"); }
        }
        public static string Language
        {
            get { return Read("language.txt"); }
            set { Save("language.txt", value); }
        }
        static string Profile(string id, bool surround)
        {
            string key = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(id)).Replace('/', '_');
            return key + (surround ? "-51.txt" : "-20.txt");
        }
        public static void Remember(string id, State s)
        {
            if (s.Physical == s.Format.Mask && s.Full.HasValue && (s.Full.Value & ~s.Format.Mask) == 0)
                Save(Profile(id, s.Format.Surround), s.Format.Mask + " " + s.Full.Value);
        }
        public static bool Recall(string id, bool surround, out uint mask, out uint full)
        {
            mask = full = 0;
            string[] parts = Read(Profile(id, surround)).Split(' ');
            return parts.Length == 2 && uint.TryParse(parts[0], out mask) && uint.TryParse(parts[1], out full)
                && (surround ? (mask == Wave.Side || mask == Wave.Rear) : mask == Wave.Stereo) && (full & ~mask) == 0;
        }
    }

    sealed class State
    {
        public Wave Format;
        public uint? Physical, Full;

        public static State Read(Audio audio, string id)
        {
            return new State { Format = audio.Format(id), Physical = audio.Speakers(id, 3), Full = audio.Speakers(id, 6) };
        }

        public bool Matches(Audio audio, string id)
        {
            var actual = Read(audio, id);
            if (!Format.Equals(actual.Format) || Physical != actual.Physical || Full != actual.Full) return false;
            Wave mix = audio.Mix(id);
            return mix.Channels == Format.Channels && mix.Rate == Format.Rate &&
                (mix.Mask == Format.Mask || (mix.Two && Format.Two));
        }

        public State Target(Audio audio, string id, bool surround)
        {
            uint mask, full;
            if (!Settings.Recall(id, surround, out mask, out full))
            {
                mask = surround ? Wave.Side : Wave.Stereo;
                full = Full == Format.Mask ? mask : (Full.GetValueOrDefault() & mask);
            }
            Wave next = Format.Change(mask);
            int hr = audio.Support(id, next);
            const int Unsupported = unchecked((int)0x88890008);
            if (hr == Unsupported && surround)
            {
                uint other = mask == Wave.Side ? Wave.Rear : Wave.Side;
                next = Format.Change(other);
                full = (full & 15) | (other == Wave.Rear ? (full & 0x600) >> 5 : (full & 0x30) << 5);
                hr = audio.Support(id, next);
            }
            if (hr == Unsupported)
                throw new InvalidOperationException(Ui.Unsupported(next));
            if (hr != 0) throw new COMException(Ui.CheckFailed, hr);
            return new State { Format = next, Physical = Physical.HasValue ? (uint?)next.Mask : null, Full = Full.HasValue ? (uint?)full : null };
        }

        public void Apply(Audio audio, string id)
        {
            if (!audio.Format(id).Equals(Format)) audio.SetFormat(id, Format);
            if (Physical.HasValue && audio.Speakers(id, 3) != Physical)
                audio.SetSpeakers(id, 3, Physical.Value);
            if (Full.HasValue && audio.Speakers(id, 6) != Full)
                audio.SetSpeakers(id, 6, Full.Value);

            // Some drivers rebuild the endpoint asynchronously. Check a fresh WASAPI client.
            for (int i = 0; i < 12; i++)
            {
                Thread.Sleep(i == 0 ? 50 : 100);
                try { if (Matches(audio, id)) return; }
                catch (COMException) { if (i == 11) throw; }
            }
            throw new InvalidOperationException(Ui.Unconfirmed);
        }
    }

    sealed class Report
    {
        public Output Output;
        public Wave Format;
        public string Name
        {
            get
            {
                return Output.Name.Replace(" (NVIDIA High Definition Audio)", "")
                    .Replace("Динамики (Realtek(R) Audio)", "Realtek").Replace("Speakers (Realtek(R) Audio)", "Realtek");
            }
        }
    }

    static class Switch
    {
        public static Report Current()
        {
            using (var audio = new Audio())
            {
                Output output = audio.Resolve(Settings.Device);
                return new Report { Output = output, Format = audio.Format(output.Id) };
            }
        }
        public static Report Run(bool? surround)
        {
            return WithLock((audio, output) => RunOn(audio, output, surround));
        }

        public static Report SetQuality(ushort depth, uint frequency, Report expected = null)
        {
            return WithLock((audio, output) => SetQualityOn(audio, output, depth, frequency, expected));
        }

        static Report WithLock(Func<Audio, Output, Report> action)
        {
            using (var guard = new Mutex(false, @"Local\SpeakerSwitch-Audio-77A73F2B"))
            {
                try { if (!guard.WaitOne(0)) return null; }
                catch (AbandonedMutexException) { }
                try
                {
                    using (var audio = new Audio())
                    {
                        Output output = audio.Resolve(Settings.Device);
                        return action(audio, output);
                    }
                }
                finally { guard.ReleaseMutex(); }
            }
        }

        public static Report SetQualityOn(Audio audio, Output output, ushort depth, uint frequency, Report expected = null)
        {
            var before = State.Read(audio, output.Id);
            if (expected != null && (output.Id != expected.Output.Id || !before.Format.Equals(expected.Format)))
                throw new InvalidOperationException(Ui.Reopen);
            Wave selected = audio.ChooseFormat(output.Id, before.Format, depth, frequency);
            if (selected.Equals(before.Format)) return new Report { Output = output, Format = selected };
            var next = new State { Format = selected, Physical = before.Physical, Full = before.Full };
            return ApplyChange(audio, output, before, next);
        }

        public static Report RunOn(Audio audio, Output output, bool? surround)
        {
            string id = output.Id;
            State before = State.Read(audio, id);
            Wave format = before.Format;
            if (!format.CanConfigure)
                throw new InvalidOperationException(Ui.UsePcm);
            bool want = surround ?? format.Two;
            if (want == format.Surround) return new Report { Output = output, Format = format };
            State next = before.Target(audio, id, want);
            return ApplyChange(audio, output, before, next);
        }

        static Report ApplyChange(Audio audio, Output output, State before, State next)
        {
            string id = output.Id;
            Wave format = before.Format;
            if (!before.Matches(audio, id))
                throw new InvalidOperationException(Ui.Changed);
            if (format.Channels != next.Format.Channels) Settings.Remember(id, before);
            try { next.Apply(audio, id); }
            catch (Exception change)
            {
                try { before.Apply(audio, id); }
                catch (Exception restore)
                {
                    throw new InvalidOperationException(Ui.RestoreFailed(format.Mode + " · " + format.Quality) + "\n" + Explain(change) + "\n" + Explain(restore));
                }
                throw new InvalidOperationException(Ui.Kept(format.Mode + " · " + format.Quality) + "\n" + Explain(change));
            }
            return new Report { Output = output, Format = next.Format };
        }

        public static string Explain(Exception e)
        {
            if (e is COMException)
                return Ui.AudioError(e.HResult);
            return e.Message;
        }
    }
}
