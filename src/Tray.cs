using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SpeakerSwitch
{
    sealed class PauseKey : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        public event Action Pressed;
        public bool Enabled { get; private set; }
        public PauseKey() { CreateHandle(new CreateParams { Parent = new IntPtr(-3) }); }
        public void Set(bool enable)
        {
            if (enable == Enabled) return;
            if (enable && !RegisterHotKey(Handle, 1, 0x4000, (uint)Keys.Pause))
                throw new InvalidOperationException(Ui.PauseBusy);
            if (!enable) UnregisterHotKey(Handle, 1);
            Enabled = enable;
        }
        protected override void WndProc(ref Message msg)
        {
            if (msg.Msg == 0x0312 && msg.WParam.ToInt32() == 1 && Enabled && Pressed != null) Pressed();
            else base.WndProc(ref msg);
        }
        public void Dispose() { Set(false); DestroyHandle(); }
    }

    sealed class Tray : ApplicationContext
    {
        readonly NotifyIcon icon = new NotifyIcon();
        readonly Icon stereo = Artwork.Badge(false), surround = Artwork.Badge(true);
        readonly Icon neutral = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly PauseKey pause = new PauseKey();
        readonly Timer poll = new Timer { Interval = 6000 };
        readonly Stopwatch debounce = new Stopwatch();
        Overlay overlay;
        bool busy;

        public Tray(bool quietStart = false)
        {
            icon.Icon = neutral;
            icon.Text = Ui.Title + " 2.0 ↔ 5.1";
            icon.ContextMenuStrip = menu;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                BuildMenu();
                e.Cancel = false;
            };
            icon.MouseClick += delegate(object sender, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Change(null); };
            pause.Pressed += delegate { Change(null); };
            icon.Visible = true;
            poll.Tick += delegate { if (!busy && !menu.Visible) Refresh(); };
            poll.Start();
            try { pause.Set(Settings.PauseKey); }
            catch (Exception ex) { if (!quietStart) Program.Alert(ex); }
            Report now = Refresh();
            // HDMI outputs may appear after sign-in. Keep polling without a startup popup.
            if (quietStart) return;
            if (now != null) Show(now, true);
            else icon.ShowBalloonTip(4500, Ui.Title, Ui.SelectHint, ToolTipIcon.Warning);
        }

        void Show(Report result, bool first)
        {
            if (overlay != null && !overlay.IsDisposed) overlay.Close();
            overlay = new Overlay(result, first);
            overlay.Show();
        }
        void Update(Report now)
        {
            Icon badge = now == null ? neutral : now.Format.Surround ? surround : now.Format.Two ? stereo : neutral;
            string hint = now == null ? Ui.SelectOutput : now.Format.Mode + " · " + now.Format.Quality + " · " + now.Name;
            if (hint.Length > 41) hint = hint.Substring(0, 40) + "…";
            hint += "\n" + Ui.Hint;
            if (icon.Icon != badge) icon.Icon = badge;
            if (icon.Text != hint) icon.Text = hint;
        }
        Report Refresh()
        {
            Report now;
            try { now = Switch.Current(); }
            catch { now = null; }
            Update(now);
            return now;
        }
        void Change(bool? target)
        {
            if (busy || (target == null && debounce.IsRunning && debounce.ElapsedMilliseconds < SystemInformation.DoubleClickTime)) return;
            debounce.Restart();
            PerformChange(() => Switch.Run(target));
        }
        void PerformChange(Func<Report> action)
        {
            if (busy) return;
            busy = true;
            try
            {
                var result = action();
                if (result != null)
                {
                    Update(result);
                    Show(result, false);
                }
            }
            catch (Exception ex) { Refresh(); Program.Alert(ex); }
            finally { busy = false; }
        }

        static ToolStripMenuItem Item(string title, bool check, Action action)
        {
            var item = new ToolStripMenuItem(title.Replace("&", "&&")) { Checked = check, Enabled = action != null };
            if (action != null) item.Click += delegate
            {
                try { action(); }
                catch (Exception e) { Program.Alert(e); }
            };
            return item;
        }
        void Select(string id)
        {
            Settings.Device = id;
            Report now = Refresh();
            if (now != null) Show(now, false);
        }
        void SetLanguage(string choice)
        {
            Settings.Language = choice;
            Ui.Use(choice);
            var now = Refresh();
            if (now != null) Show(now, true);
            else icon.ShowBalloonTip(4500, Ui.Title, Ui.SelectHint, ToolTipIcon.Warning);
        }
        ToolStripMenuItem FormatMenu(Report now)
        {
            var menuItem = new ToolStripMenuItem(Ui.FormatMenu) { Name = "formats" };
            if (now == null || !now.Format.CanConfigure)
            {
                menuItem.Enabled = false;
                menuItem.ToolTipText = now == null ? Ui.Unavailable : Ui.UsePcm;
                return menuItem;
            }
            try
            {
                using (var audio = new Audio())
                {
                    ushort previous = 0;
                    foreach (var candidate in audio.Formats(now.Output.Id, now.Format))
                    {
                        if (previous != 0 && previous != candidate.ValidBits)
                            menuItem.DropDownItems.Add(new ToolStripSeparator());
                        previous = candidate.ValidBits;
                        Wave format = candidate;
                        var choice = Item(format.Quality, format.Equals(now.Format),
                            () => PerformChange(() => Switch.SetQuality(format.ValidBits, format.Rate, now)));
                        choice.Tag = format;
                        menuItem.DropDownItems.Add(choice);
                    }
                }
            }
            catch (Exception ex)
            {
                menuItem.DropDownItems.Add(Item(Ui.CheckFailed, false, null));
                menuItem.ToolTipText = Switch.Explain(ex);
            }
            return menuItem;
        }
        static ToolStripMenuItem StartupItem()
        {
            try
            {
                bool enabled = Startup.Enabled;
                var item = Item(Ui.Startup, enabled, () => Startup.Enabled = !enabled);
                item.ToolTipText = Ui.StartupDescription;
                return item;
            }
            catch (InvalidOperationException ex)
            {
                var item = Item(Ui.Startup, false, () => Program.Alert(ex));
                item.CheckState = CheckState.Indeterminate;
                item.ToolTipText = ex.Message;
                return item;
            }
        }
        void BuildMenu()
        {
            while (menu.Items.Count > 0) menu.Items[0].Dispose();
            var now = Refresh();
            menu.Items.Add(Item(now == null ? Ui.Unavailable : now.Name + "  ·  " + now.Format.Mode + "  ·  " + now.Format.Quality, false, null));
            menu.Items.Add(new ToolStripSeparator());
            var two = Item(Ui.Stereo + "  2.0", now != null && now.Format.Two, () => Change(false));
            var six = Item(Ui.Surround + "  5.1", now != null && now.Format.Surround, () => Change(true));
            two.Enabled = six.Enabled = now != null;
            menu.Items.Add(two);
            menu.Items.Add(six);
            menu.Items.Add(FormatMenu(now));
            menu.Items.Add(new ToolStripSeparator());
            var devices = new ToolStripMenuItem(Ui.Output) { Name = "outputs" };
            try
            {
                string selected = Settings.Device;
                devices.DropDownItems.Add(Item(Ui.DefaultOutput, selected.Length == 0, () => Select("")));
                using (var audio = new Audio())
                {
                    foreach (var output in audio.Outputs())
                    {
                        string id = output.Id;
                        bool pinned = selected.Length > 0 && (now == null ? selected == id : now.Output.Id == id);
                        devices.DropDownItems.Add(Item(output.Name, pinned, () => Select(id)));
                    }
                }
            }
            catch { devices.DropDownItems.Add(Item(Ui.ListFailed, false, null)); }
            menu.Items.Add(devices);
            menu.Items.Add(Item(Ui.Pause, pause.Enabled, delegate
            {
                bool old = pause.Enabled;
                pause.Set(!old);
                try { Settings.PauseKey = !old; }
                catch { pause.Set(old); throw; }
            }));
            var startup = StartupItem();
            startup.Name = "startup";
            menu.Items.Add(startup);
            var languages = new ToolStripMenuItem(Ui.Language) { Name = "languages" };
            languages.DropDownItems.Add(Item(Ui.Automatic, Ui.Choice == "auto", () => SetLanguage("auto")));
            languages.DropDownItems.Add(Item("English", Ui.Choice == "en", () => SetLanguage("en")));
            languages.DropDownItems.Add(Item("Русский", Ui.Choice == "ru", () => SetLanguage("ru")));
            menu.Items.Add(languages);
            menu.Items.Add(Item(Ui.SoundPanel, false, delegate
            {
                string sys = Environment.SystemDirectory;
                Process.Start(new ProcessStartInfo(Path.Combine(sys, "control.exe"), "mmsys.cpl") { WorkingDirectory = sys });
            }));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item(Ui.Exit, false, ExitThread));
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                poll.Dispose();
                pause.Dispose();
                if (overlay != null && !overlay.IsDisposed) overlay.Close();
                icon.Visible = false;
                icon.Dispose();
                menu.Dispose();
                stereo.Dispose();
                surround.Dispose();
                if (neutral != null) neutral.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
