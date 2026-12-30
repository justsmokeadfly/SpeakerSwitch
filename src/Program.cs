using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("SpeakerSwitch 2.0 ↔ 5.1")]
[assembly: AssemblyProduct("SpeakerSwitch")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyDescription("Stereo and 5.1 speaker switcher for Windows")]

namespace SpeakerSwitch
{
    static class Program
    {
        public static void Alert(Exception ex)
        {
            MessageBox.Show(Switch.Explain(ex), Ui.Title + " 2.0 ↔ 5.1", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        static void WriteResult(Stream stream, string message)
        {
            // A Windows GUI process can have redirected pipes without a console code page.
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.WriteLine(message);
        }
        [STAThread]
        static int Main(string[] args)
        {
            bool quiet = Array.Exists(args, arg => String.Equals(arg, "/quiet", StringComparison.OrdinalIgnoreCase));
            string command = "";
            ushort depth = 0;
            uint frequency = 0;
            try
            {
                Ui.Use(Settings.Language);
                for (int i = 0; i < args.Length; i++)
                {
                    string key = args[i].ToLowerInvariant();
                    if (key == "/quiet") continue;
                    if (command == "" && key == "/format")
                    {
                        command = key;
                        if (i + 2 >= args.Length ||
                            !ushort.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out depth) ||
                            !uint.TryParse(args[++i], NumberStyles.None, CultureInfo.InvariantCulture, out frequency) ||
                            (depth != 16 && depth != 24 && depth != 32) || frequency < 8000 || frequency > 768000)
                            throw new ArgumentException(Ui.FormatHelp);
                    }
                    else if (command == "" && (key == "/stereo" || key == "/surround" || key == "/toggle" || key == "/tray" || key == "/status"))
                        command = key;
                    else throw new ArgumentException(Ui.Commands);
                }
                if (command == "" && quiet) return 2;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (command == "/tray")
                {
                    bool first;
                    using (var guard = new Mutex(true, @"Local\SpeakerSwitch-Tray-77A73F2B", out first))
                    {
                        if (first)
                        {
                            try { using (var tray = new Tray(quiet)) Application.Run(tray); }
                            finally { guard.ReleaseMutex(); }
                            return 0;
                        }
                        if (quiet) return 0;
                        command = "/status";
                    }
                }
                bool? target = command == "/stereo" ? false : command == "/surround" ? true : (bool?)null;
                Report result = command == "/status" ? Switch.Current() :
                    command == "/format" ? Switch.SetQuality(depth, frequency) : Switch.Run(target);
                if (result == null) return 3;
                if (quiet) WriteResult(Console.OpenStandardOutput(), result.Output.Name + " | " + result.Format.Mode + " | " + result.Format);
                else using (var overlay = new Overlay(result, false)) Application.Run(overlay);
                return 0;
            }
            catch (Exception ex)
            {
                if (quiet) WriteResult(Console.OpenStandardError(), Switch.Explain(ex));
                else Alert(ex);
                return 1;
            }
        }
    }
}
