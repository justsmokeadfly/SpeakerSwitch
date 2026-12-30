using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Reflection;
using System.Windows.Forms;

namespace SpeakerSwitch
{
    // Compile with /define:TEST to isolate preferences and the Startup folder.
    static class SmokeTests
    {
        static void Check(bool success, string message)
        {
            if (!success) throw new Exception(message);
            Console.WriteLine("OK " + message);
        }

        static void CheckFormats(Report now, ToolStripMenuItem menu)
        {
            var pairs = new HashSet<string>();
            int selected = 0;
            foreach (ToolStripItem entry in menu.DropDownItems)
            {
                var item = entry as ToolStripMenuItem;
                if (item == null) continue;
                var sample = (Wave)item.Tag;
                if (!pairs.Add(sample.Quality) || sample.Quality != item.Text ||
                    sample.Mask != now.Format.Mask || sample.Channels != now.Format.Channels ||
                    sample.ValidBits > sample.Bits || sample.Alignment * 8 != sample.Channels * sample.Bits ||
                    sample.BytesPerSecond != sample.Rate * sample.Alignment ||
                    item.Checked != sample.Equals(now.Format))
                    throw new Exception("Invalid or duplicate PCM format " + sample);
                if (item.Checked) ++selected;
            }
            Check(selected == 1, "Selected format " + now.Format.Quality + " in " + pairs.Count + " options");
        }

        static void CheckStartup(Tray tray, ContextMenuStrip menu, MethodInfo build)
        {
            string path = Startup.ShortcutPath;
            Check(path == Path.Combine(Settings.Folder, "Startup", "SpeakerSwitch.lnk"), "Isolated Startup folder");
            Func<ToolStripMenuItem> refresh = delegate
            {
                build.Invoke(tray, null);
                return (ToolStripMenuItem)menu.Items["startup"];
            };
            var item = refresh();
            Check(item.Enabled && !item.Checked && !File.Exists(path), "Startup is opt-in");
            item.PerformClick();
            Check(File.Exists(path) && refresh().CheckState == CheckState.Checked, "Startup enabled from tray");
            Startup.Enabled = true;
            Check(Directory.GetFiles(Path.GetDirectoryName(path)).Length == 1, "Single startup shortcut");
            var link = (IShellLinkW)new ShellLink();
            try
            {
                var file = (IPersistFile)link;
                file.Load(path, 0);
                var args = new StringBuilder(256);
                link.GetArguments(args, args.Capacity);
                Check(args.ToString() == "/tray /quiet", "Silent startup command");
                refresh().PerformClick();
                Check(!File.Exists(path) && !refresh().Checked, "Startup disabled from tray");

                // Simulate another command taking the name while the menu is open.
                link.SetArguments("/toggle");
                file.Save(path, true);
                foreach (bool enable in new[] { true, false })
                {
                    try { Startup.Enabled = enable; throw new Exception("Conflicting shortcut accepted"); }
                    catch (InvalidOperationException ex) { Check(ex.Message == Ui.StartupConflict, "Conflicting shortcut protected"); }
                }
                Check(File.Exists(path) && refresh().CheckState == CheckState.Indeterminate, "Conflict visible in menu");
                File.Delete(path);
                Check(!refresh().Checked, "Startup state refreshed after external change");
            }
            finally { Marshal.ReleaseComObject(link); }
        }

#if !TEST
#error Compile this test with /define:TEST
#endif
        [STAThread]
        public static int Main()
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                var previous = CultureInfo.CurrentUICulture;
                foreach (string culture in new[] { "ru-RU", "en-US", "fr-FR" })
                {
                    Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                    Ui.Use("auto");
                    Check(Ui.Russian == (culture == "ru-RU"), "Language for " + culture);
                }
                Thread.CurrentThread.CurrentUICulture = previous;
                Ui.Use(Settings.Language);
                var now = Switch.Current();
                Console.WriteLine(now.Name + " " + now.Format.Mode);
                using (var audio = new Audio())
                {
                    foreach (var o in audio.Outputs())
                    {
                        State s = State.Read(audio, o.Id);
                        Check(s.Matches(audio, o.Id), "Current mix " + o.Name);
                        var current = audio.ChooseFormat(o.Id, s.Format, s.Format.ValidBits, s.Format.Rate);
                        Check(current.Equals(s.Format), "Preserve current sample packing");
                        var preview = s.Format.WithQuality(16, 44100, 16);
                        Check(preview.Alignment == s.Format.Channels * 2 && preview.BytesPerSecond == 44100 * preview.Alignment,
                            "16-bit alignment");
                        var packed = s.Format.WithQuality(24, 96000, 24);
                        var padded = s.Format.WithQuality(24, 96000, 32);
                        Check(packed.Quality == padded.Quality && packed.Alignment * 4 == padded.Alignment * 3, "24-bit containers");
                        try
                        {
                            var stale = new Report { Output = new Output { Id = "missing" }, Format = s.Format };
                            Switch.SetQualityOn(audio, o, s.Format.ValidBits, s.Format.Rate, stale);
                            throw new Exception("Accepted a stale selection");
                        }
                        catch (InvalidOperationException ex) { Check(ex.Message == Ui.Reopen, "Stale selection rejected"); }
                        var next = s.Target(audio, o.Id, !s.Format.Surround);
                        Check(next.Format.Channels != s.Format.Channels && next.Format.Rate == s.Format.Rate &&
                            next.Format.ValidBits == s.Format.ValidBits, "Target " + next.Format);
                        Check(next.Format.Change(s.Format.Mask).Equals(s.Format), "Round-trip format");
                    }
                    try { audio.Resolve("not-a-device"); throw new Exception("Stale device accepted"); }
                    catch (InvalidOperationException) { Console.WriteLine("OK stale device rejected"); }
                }
                var fields = BindingFlags.Instance | BindingFlags.NonPublic;
                var overlayField = typeof(Tray).GetField("overlay", fields);
                var iconField = typeof(Tray).GetField("icon", fields);
                using (var silent = new Tray(true))
                {
                    Check(overlayField.GetValue(silent) == null, "Quiet sign-in with audio");
                    Check(((NotifyIcon)iconField.GetValue(silent)).Visible, "Tray icon visible");
                }
                Settings.Device = "{0.0.0.00000000}.{" + Guid.NewGuid() + "}";
                using (var waiting = new Tray(true))
                {
                    var icon = (NotifyIcon)iconField.GetValue(waiting);
                    Check(overlayField.GetValue(waiting) == null && icon.Visible && icon.Text.Contains(Ui.SelectOutput),
                        "Quiet sign-in without an audio output");
                    Settings.Device = "";
                    var poll = (System.Windows.Forms.Timer)typeof(Tray).GetField("poll", fields).GetValue(waiting);
                    Check(poll.Enabled, "Retry timer enabled");
                    typeof(System.Windows.Forms.Timer).GetMethod("OnTick", fields).Invoke(poll, new object[] { EventArgs.Empty });
                    Check(overlayField.GetValue(waiting) == null && icon.Text.Contains(now.Format.Mode),
                        "Silent recovery when an audio output appears");
                }
                using (var tray = new Tray())
                {
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var build = typeof(Tray).GetMethod("BuildMenu", flags);
                    var menu = (ContextMenuStrip)typeof(Tray).GetField("menu", flags).GetValue(tray);
                    for (int i = 0; i < 10; ++i) build.Invoke(tray, null);
                    Check(menu.Items.Count == 13, "Menu refreshed");
                    CheckStartup(tray, menu, build);
                    var outputs = (ToolStripMenuItem)menu.Items["outputs"];
                    Check(outputs.DropDownItems.Count >= 2, "Menu outputs");
                    foreach (string language in new[] { "en", "ru", "auto" })
                    {
                        var languages = (ToolStripMenuItem)menu.Items["languages"];
                        int index = language == "en" ? 1 : language == "ru" ? 2 : 0;
                        languages.DropDownItems[index].PerformClick();
                        Check(Ui.Choice == language && Settings.Language == language, "Language persisted " + language);
                        Ui.Use(Settings.Language);
                        build.Invoke(tray, null);
                        var selected = (ToolStripMenuItem)((ToolStripMenuItem)menu.Items["languages"]).DropDownItems[index];
                        CheckFormats(now, (ToolStripMenuItem)menu.Items["formats"]);
                        Check(selected.Checked && menu.Items[2].Text == (Ui.Russian ? "Стерео  2.0" : "Stereo  2.0"), "Menu " + language);
                        Check(menu.Items["startup"].Text == (Ui.Russian ? "Запускать вместе с Windows" : "Start with Windows"), "Startup label " + language);
                        Check(Ui.Quality(24, 44100) == (Ui.Russian ? "24 бит  ·  44,1 кГц" : "24-bit  ·  44.1 kHz"), "Units " + language);
                        Check(Ui.Disconnected.Contains(Ui.Russian ? "отключён" : "disconnected"), "Error message " + language);
                    }
                    var popup = (Overlay)typeof(Tray).GetField("overlay", flags).GetValue(tray);
                    Check(popup.Visible && !popup.ShowInTaskbar, "Overlay opened");
                    using (var timer = new System.Windows.Forms.Timer { Interval = 3300 })
                    {
                        timer.Tick += delegate { timer.Stop(); tray.ExitThread(); };
                        timer.Start();
                        Application.Run(tray);
                    }
                    Check(popup.IsDisposed, "Overlay disappeared");
                }
                Check(Switch.Current().Format.Equals(now.Format), "No audio change at startup");
                return 0;
            }
            catch (Exception e) { Console.WriteLine(e); return 1; }
        }
    }
}
