using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Store a copy, never a reference to a card's live settings.
sealed class ScreenMode
{
    public int Brightness, Power, Mode, Begin, End;

    public bool Valid()
    {
        return Brightness >= 0 && Brightness <= 100 && Power >= 1 && Power <= 100
            && Mode >= 0 && Mode <= 2 && Begin >= 0 && Begin < 24 && End >= 0 && End < 24
            && Begin != End;
    }

    public static ScreenMode Read(Card c)
    {
        Pref p = c.D.P;
        return new ScreenMode { Brightness = c.light.Value, Power = p.Power, Mode = p.Mode, Begin = p.Begin, End = p.End };
    }

    public bool Matches(Card c)
    {
        Pref p = c.D.P;
        return c.light.Enabled && Brightness == c.light.Value && Power == p.Power &&
               Mode == p.Mode && Begin == p.Begin && End == p.End;
    }
}

sealed class SavedMode
{
    public string Name;
    public bool Scheduled;
    public int StartMinute = 21 * 60;
    public Dictionary<string, ScreenMode> Screens = new Dictionary<string, ScreenMode>();

    public int EndMinute = -1;
    public static string Hour(int value)
    {
        return (value / 60).ToString("00") + ":" + (value % 60).ToString("00");
    }

    public string TimeLabel() { return Hour(StartMinute) + "–" + Hour(EndMinute); }
    public static bool Contains(int from, int until, int minute)
    {
        return from < until ? minute >= from && minute < until : minute >= from || minute < until;
    }
    public SavedMode Copy() { return (SavedMode)MemberwiseClone(); }

    public string MenuLabel()
    {
        return Name.Replace("&","&&") + (Scheduled ? "    ·    " + TimeLabel() : "");
    }

    // Only built-in examples use a wildcard. User modes match stable Windows screen IDs.
    public ScreenMode For(string id)
    {
        ScreenMode entry;
        return Screens.TryGetValue(id, out entry) || Screens.TryGetValue("*", out entry) ? entry : null;
    }

    public static SavedMode Capture(string name, IEnumerable<Card> cards, SavedMode previous)
    {
        var result = new SavedMode { Name = name, EndMinute = 7 * 60 };
        if (previous != null)
        {
            result.Scheduled = previous.Scheduled;
            result.StartMinute = previous.StartMinute;
            result.EndMinute = previous.EndMinute;
            foreach (var pair in previous.Screens)
                if (pair.Key != "*") result.Screens.Add(pair.Key, pair.Value);
        }
        foreach (var c in cards)
            result.Screens[c.D.Id] = ScreenMode.Read(c);
        return result;
    }

    public static SavedMode Example(string name, int brightness, int power, int enabled)
    {
        var item = new SavedMode { Name = name, StartMinute = (name == "Ders" ? 9 : name == "Oyun" ? 18 : 21) * 60 };
        item.EndMinute = (name == "Ders" ? 18 : name == "Oyun" ? 21 : 9) * 60;
        item.Screens["*"] = new ScreenMode { Brightness = brightness, Power = power, Mode = enabled, Begin = 21, End = 7 };
        return item;
    }
}

static class ModeStore
{
    public static string ValidateTime(IEnumerable<SavedMode> list, SavedMode current, int from, int until, bool enabled)
    {
        if (from == until) return "Başlangıç ve bitiş aynı olamaz.";
        if (!enabled) return "";
        var conflict = list.FirstOrDefault(m => m != current && m.Scheduled &&
            (SavedMode.Contains(from,until,m.StartMinute) || SavedMode.Contains(m.StartMinute,m.EndMinute,from)));
        return conflict == null ? "" : "“" + conflict.Name + "” (" + conflict.TimeLabel() + ") ile saatler çakışıyor.";
    }

    public static SavedMode ActiveAt(IEnumerable<SavedMode> modes, DateTime now)
    {
        int minute = now.Hour * 60 + now.Minute;
        return modes.FirstOrDefault(m => m.Scheduled && SavedMode.Contains(m.StartMinute,m.EndMinute,minute));
    }

    public static List<SavedMode> Defaults()
    {
        return new List<SavedMode> {
            SavedMode.Example("Ders", 55, 25, 1),
            SavedMode.Example("Oyun", 75, 50, 0),
            SavedMode.Example("Gece", 25, 70, 1)
        };
    }

    public static bool NameOk(string name, IEnumerable<SavedMode> modes, SavedMode current)
    {
        return !String.IsNullOrWhiteSpace(name) && name.Length <= 32 && !name.Any(Char.IsControl)
            && !modes.Any(m => m != current && String.Equals(m.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase));
    }

    public static List<SavedMode> Parse(string json)
    {
        var data = Home.Json.Deserialize<List<SavedMode>>(json);
        if (data == null) throw new InvalidDataException();
        var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        var times = new HashSet<int>();
        foreach (var m in data)
        {
            if (m == null || !NameOk(m.Name, Enumerable.Empty<SavedMode>(), null) || !names.Add(m.Name.Trim())
                || m.StartMinute < 0 || m.StartMinute >= 1440 || (m.Scheduled && !times.Add(m.StartMinute))
                || m.Screens == null || m.Screens.Count == 0 ||
                m.Screens.Any(i => String.IsNullOrEmpty(i.Key) || i.Value == null || !i.Value.Valid()))
                throw new InvalidDataException();
            // Legacy per-monitor timers become a static light setting. Do not
            // schedule brightness changes without an explicit mode opt-in.
            var legacy = m.Screens.Values.Where(s => s.Mode == 2).ToList();
            if (legacy.Count > 0 && !m.Scheduled)
                m.StartMinute = legacy.Min(s => s.Begin) * 60;
            foreach (var screen in legacy) screen.Mode = 1;
        }
        // Older modes had only a start. Preserve consecutive starts, including midnight.
        foreach (var m in data)
        {
            if (m.EndMinute == -1)
            {
                var next = data.Where(n => n != m && n.Scheduled)
                    .OrderBy(n => (n.StartMinute - m.StartMinute + 1440) % 1440).FirstOrDefault();
                m.EndMinute = next != null && m.Scheduled ? next.StartMinute : (m.StartMinute + 480) % 1440;
            }
            if (m.EndMinute < 0 || m.EndMinute >= 1440 || m.EndMinute == m.StartMinute) throw new InvalidDataException();
        }
        foreach (var m in data)
            if (ValidateTime(data,m,m.StartMinute,m.EndMinute,m.Scheduled).Length != 0) throw new InvalidDataException();
        return data;
    }

    public static void Write(string path, List<SavedMode> modes)
    {
        string contents = Home.Json.Serialize(modes);
        Parse(contents);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, contents, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

sealed class ModeEditor : Form
{
    public readonly TextBox ModeName;
    public ModeEditor(SavedMode current, IEnumerable<SavedMode> modes)
    {
        Text = current == null ? "Yeni mod" : "Mod adını değiştir";
        ClientSize = new Size(424, 201);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        BackColor = Art.Bg;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        Controls.Add(new Label { Text = "Mod adı", Font = Art.F(16,true), ForeColor = Art.Text,
            Bounds = new Rectangle(20,18,373,25) });
        ModeName = new TextBox { Text = current == null ? "" : current.Name, MaxLength = 32,
            AccessibleName = "Mod adı", Font = Art.F(18), ForeColor = Art.Text, BackColor = Art.Panel,
            Bounds = new Rectangle(22,49,380,32) };
        Controls.Add(ModeName);
        var error = new Label { ForeColor = Art.Gold, Font = Art.F(14), Bounds = new Rectangle(20,90,386,42) };
        Controls.Add(error);
        CancelButton = new Chip(this,"Vazgeç",162,142,112,39, delegate { DialogResult = DialogResult.Cancel; });
        var ok = new Chip(this,"Kaydet",280,142,122,39,delegate {
            if (!ModeStore.NameOk(ModeName.Text, modes, current))
            {
                error.Text = "1–32 karakterlik, kullanılmayan bir ad gir.";
                ModeName.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        });
        ok.Active = true;
        AcceptButton = ok;
        Shown += delegate { ModeName.Focus(); ModeName.SelectAll(); };
    }
}

sealed class TimeEditor : Form
{
    public readonly DateTimePicker Start, End;
    public int From { get { return Start.Value.Hour * 60 + Start.Value.Minute; } }
    public int Until { get { return End.Value.Hour * 60 + End.Value.Minute; } }
    DateTimePicker Field(string label, int minute, int x)
    {
        Controls.Add(new Label { Text = label, Font = Art.F(15,true), ForeColor = Art.Text,
            Bounds = new Rectangle(x,19,160,26) });
        var picker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH':'mm",
            ShowUpDown = true, AccessibleName = label, Font = Art.F(20,true),
            Bounds = new Rectangle(x,54,161,35), Value = DateTime.Today.AddMinutes(minute) };
        Controls.Add(picker);
        return picker;
    }
    public TimeEditor(SavedMode current, IEnumerable<SavedMode> modes, bool focusEnd)
    {
        Text = current.Name + " · Zamanlama";
        ClientSize = new Size(390,213);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        BackColor = Art.Bg;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.None;
        Start = Field("Başlangıç",current.StartMinute,22);
        End = Field("Bitiş",current.EndMinute,206);
        var error = new Label { ForeColor = Art.Gold, Font = Art.F(14), UseMnemonic = false,
            Bounds = new Rectangle(20,97,350,49) };
        Controls.Add(error);
        CancelButton = new Chip(this,"Vazgeç",126,154,112,39, delegate { DialogResult = DialogResult.Cancel; });
        var ok = new Chip(this,"Kaydet",246,154,122,39,delegate {
            error.Text = ModeStore.ValidateTime(modes, current, From, Until, current.Scheduled);
            if (error.Text.Length == 0) DialogResult = DialogResult.OK;
        });
        ok.Active = true;
        AcceptButton = ok;
        Shown += delegate { (focusEnd ? End : Start).Focus(); };
    }
}

// The two monitor cards are views of one saved mode.
sealed class TimerButton : Button
{
    readonly bool toggle;
    bool hover;
    public bool On;
    public string TimeText;
    public TimerButton(Control owner, string label, Rectangle bounds, bool isToggle, Action action)
    {
        Text = label;
        Bounds = bounds;
        toggle = isToggle;
        AccessibleRole = toggle ? AccessibleRole.CheckButton : AccessibleRole.PushButton;
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Click += delegate { action(); };
        MouseEnter += delegate { hover = true; Invalidate(); };
        MouseLeave += delegate { hover = false; Invalidate(); };
        owner.Controls.Add(this);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Art.Panel);
        if (toggle)
        {
            Art.Txt(g,Text,1,0,251,Height,14,Enabled ? Art.Text : Art.Muted);
            Art.Round(g,new Rectangle(264,6,47,25),13,On ? Art.Gold : hover && Enabled ? Art.Muted : Art.Rail);
            using (var b = new SolidBrush(On ? Art.Bg : Art.Text))
                g.FillEllipse(b,On ? 289 : 267,9,19,19);
        }
        else
        {
            Art.Round(g,new Rectangle(0,0,Width-1,Height-1),9,hover && Enabled ? Art.Rail : Art.C(0x2A3445));
            Art.Txt(g,Text,11,0,76,Height,14,Art.Text,true);
            Art.Txt(g,TimeText,92,0,55,Height,16,Enabled ? Art.Blue : Art.Muted,true);
        }
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g,new Rectangle(2,2,Width-4,Height-4));
    }
}

partial class Card
{
    public TimerButton start, end, schedule;
    void AddScheduleControls()
    {
        start = new TimerButton(this,"Başlangıç",new Rectangle(24,403,152,37),false,delegate { home.EditTime(false); });
        end = new TimerButton(this,"Bitiş",new Rectangle(184,403,152,37),false,delegate { home.EditTime(true); });
        schedule = new TimerButton(this,"bu mod için zamanlayı aktif et",new Rectangle(24,449,312,37),true,home.ToggleTime);
        DisplayTimer(null);
    }
    public void DisplayTimer(SavedMode m)
    {
        start.Enabled = end.Enabled = schedule.Enabled = m != null;
        start.TimeText = m == null ? "--:--" : SavedMode.Hour(m.StartMinute);
        end.TimeText = m == null ? "--:--" : SavedMode.Hour(m.EndMinute);
        schedule.On = m != null && m.Scheduled;
        start.AccessibleName = "Başlangıç " + start.TimeText;
        end.AccessibleName = "Bitiş " + end.TimeText;
        schedule.AccessibleName = "Mod zamanlayıcısı " + (schedule.On ? "açık" : "kapalı");
        start.Invalidate(); end.Invalidate(); schedule.Invalidate();
    }
    int pendingMode = -1;

    public void LoadMode(ScreenMode value)
    {
        color.Stop();
        delay.Stop();
        ++request;
        D.P.Mode = value.Mode;
        D.P.Power = heat.Value = value.Power;
        D.P.Begin = value.Begin;
        D.P.End = value.End;
        if (!Home.Test) D.Apply();
        UpdateState();
        pendingMode = value.Brightness;
        if (pendingMode < 0) return;
        if (D.Driver == MonitorControl.Kind.Pending)
        {
            if (!busy) Detect();
        }
        else
        {
            light.Value = pendingMode;
            light.Invalidate();
            FlushMode();
        }
    }

    // One outstanding I/O operation per screen. A newer click supersedes any queued target.
    bool FlushMode()
    {
        if (pendingMode < 0 || busy || IsDisposed || D.Driver == MonitorControl.Kind.Pending) return false;
        light.Value = pendingMode;
        pendingMode = -1;
        light.Enabled = true;
        D.Status = "";
        Invalidate(true);
        if (Home.Test) D.Brightness = light.Value;
        else WriteLight();
        return true;
    }
}

partial class Home
{
    static readonly string ModesPath = Path.Combine(Path.GetDirectoryName(DataPath), "modlar.json");
    List<SavedMode> modes = ModeStore.Defaults();
    SavedMode selected;
    bool damaged;
    Panel modeRow;
    ToolTip modeTips = new ToolTip();
    ToolStripMenuItem quickModes;
    readonly Dictionary<SavedMode, Chip> buttons = new Dictionary<SavedMode, Chip>();
    string hint = "";
    DateTime lastMinute = DateTime.MinValue;
    SavedMode window, prior, priorSelection;
    bool applyingTimer;

    SavedMode PendingMode(DateTime now)
    {
        lastMinute = now.Date.AddMinutes(now.Hour * 60 + now.Minute);
        window = ModeStore.ActiveAt(modes,now);
        return window;
    }

    void ClearReturn()
    {
        prior = priorSelection = null;
    }

    void StartTimerMode(SavedMode m)
    {
        if (!Cards.Any(c => m.For(c.D.Id) != null)) return;
        if (prior == null)
        {
            priorSelection = selected;
            prior = SavedMode.Capture("",Cards,null);
            foreach (var c in Cards)
                if (!c.light.Enabled) prior.For(c.D.Id).Brightness = -1;
        }
        applyingTimer = true;
        try { UseMode(m); }
        finally { applyingTimer = false; }
    }

    public void RememberBrightness(Card card)
    {
        if (prior == null) return;
        var old = prior.For(card.D.Id);
        if (old != null && old.Brightness < 0) old.Brightness = card.D.Brightness;
    }

    void StopTimerMode()
    {
        if (prior == null) return;
        var old = prior;
        var previous = priorSelection;
        ClearReturn();
        foreach (var c in Cards)
        {
            var state = old.For(c.D.Id);
            if (state != null && selected != null && selected.For(c.D.Id) != null) c.LoadMode(state);
        }
        selected = modes.Contains(previous) ? previous : null;
        FillModeRow();
        Save();
    }

    void CheckSchedule(DateTime now)
    {
        var minute = now.Date.AddMinutes(now.Hour * 60 + now.Minute);
        if (minute == lastMinute) return;
        var previous = window;
        var oldCheck = lastMinute;
        var active = PendingMode(now);
        if (active == previous)
        {
            if (active == null) return;
            var start = now.Date.AddMinutes(active.StartMinute);
            if (start > now) start = start.AddDays(-1);
            if (start <= oldCheck) return;
        }
        if (active == null || !Cards.Any(c => active.For(c.D.Id) != null)) StopTimerMode();
        else
        {
            // At a boundary, restore monitors absent from the incoming mode.
            if (prior != null && previous != null && active != previous)
                foreach (var c in Cards)
                {
                    var state = prior.For(c.D.Id);
                    if (state != null && previous.For(c.D.Id) != null && active.For(c.D.Id) == null)
                        c.LoadMode(state);
                }
            StartTimerMode(active);
        }
    }

    public void ToggleTime()
    {
        if (selected == null) return;
        ChangeTimer(selected,selected.StartMinute,selected.EndMinute,!selected.Scheduled);
    }

    public void EditTime(bool end)
    {
        var item = selected;
        if (item == null) return;
        using (var dialog = new TimeEditor(item,modes,end))
            if (dialog.ShowDialog(this) == DialogResult.OK)
                ChangeTimer(item,dialog.From,dialog.Until,item.Scheduled);
    }

    void ChangeTimer(SavedMode m, int from, int until, bool enabled)
    {
        var problem = ModeStore.ValidateTime(modes,m,from,until,enabled);
        if (problem.Length != 0)
        {
            if (!Test) MessageBox.Show(this,problem,"Zamanlama",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        var copy = m.Copy();
        copy.StartMinute = from;
        copy.EndMinute = until;
        copy.Scheduled = enabled;
        var edited = modes.ToList();
        edited[edited.IndexOf(m)] = copy;
        if (!Store(edited)) return;
        if (selected == m) selected = copy;
        if (priorSelection == m) priorSelection = copy;
        if (window == m) window = copy;
        var previous = window;
        var active = PendingMode(DateTime.Now);
        if (previous != active)
        {
            if (active == null) StopTimerMode();
            else StartTimerMode(active);
        }
        FillModeRow();
    }

    void ReadModes()
    {
        if (Test || !File.Exists(ModesPath)) return;
        try { modes = ModeStore.Parse(File.ReadAllText(ModesPath)); }
        catch
        {
            damaged = true;
            hint = "Mod dosyası okunamadı. Eski kayıtlar korundu.";
        }
    }

    bool Store(List<SavedMode> changes)
    {
        try
        {
            if (!Test)
            {
                if (damaged && File.Exists(ModesPath))
                    File.Copy(ModesPath, ModesPath + "." + Guid.NewGuid().ToString("N") + ".invalid");
                ModeStore.Write(ModesPath, changes);
            }
            modes = changes;
            if (quickModes != null) FillTray();
            damaged = false;
            return true;
        }
        catch (Exception)
        {
            if (!Test) MessageBox.Show(this, "Modlar diske kaydedilemedi. Eski liste korundu.", "parlak i2",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
    }

    void InitModeRow(int width)
    {
        modeRow = new Panel { Bounds = new Rectangle(24, 84, width - 48, 44), BackColor = Art.Bg };
        Controls.Add(modeRow);
        FillModeRow();
    }

    void FillModeRow()
    {
        modeRow.SuspendLayout();
        modeTips.RemoveAll();
        buttons.Clear();
        while (modeRow.Controls.Count > 0) modeRow.Controls[0].Dispose();
        int width = modeRow.Width;
        int saveWidth = width > 400 ? 133 : 94;
        int available = width - saveWidth - 52;
        var ordered = modes.ToList();
        int slots = width > 400 ? 5 : 3;
        if (selected != null && ordered.IndexOf(selected) >= slots)
        {
            ordered.Remove(selected);
            ordered.Insert(slots - 1, selected);
        }
        int n = Math.Min(slots, ordered.Count);
        int size = Math.Min(146, available / Math.Max(1,n) - 6);
        for (int i = 0; i < n; i++)
        {
            SavedMode entry = ordered[i];
            var chip = new Chip(modeRow, entry.Name, i*(size+6), 2, size, 39, delegate { UseMode(entry); });
            chip.Accent = Art.Blue;
            modeTips.SetToolTip(chip, entry.Name + (entry.Scheduled ? "\nHer gün " + entry.TimeLabel() : ""));
            buttons.Add(entry, chip);
        }
        if (n == 0)
        {
            modeRow.Controls.Add(new Label { Text = "Henüz mod yok", ForeColor = Art.Muted,
                Bounds = new Rectangle(0, 0, available, 43), TextAlign = ContentAlignment.MiddleLeft });
        }
        Chip all = null;
        all = new Chip(modeRow, "•••", width-saveWidth-48, 2, 42, 39, delegate { AllModes(all); });
        all.AccessibleName = "Tüm modlar ve düzenleme";
        modeTips.SetToolTip(all, "Tüm modları göster ve düzenle");
        var save = new Chip(modeRow, width > 400 ? "+ Mod kaydet" : "+ Kaydet", width-saveWidth, 2, saveWidth, 39,
            delegate { NameMode(null); });
        save.Active = true;
        modeTips.SetToolTip(save, "Tüm ekranların şu anki ayarlarını yeni bir mod olarak kaydet");
        modeRow.ResumeLayout();

        UpdateSelection();
    }

    void FillTray()
    {
        if (quickModes == null) return;
        while (quickModes.DropDownItems.Count > 0)
        {
            var old = quickModes.DropDownItems[0];
            quickModes.DropDownItems.RemoveAt(0);
            old.Dispose();
        }
        quickModes.Enabled = modes.Count > 0;
        foreach (var m in modes)
        {
            var entry = m;
            quickModes.DropDownItems.Add(entry.MenuLabel(), null, delegate { UseMode(entry); });
        }
    }

    public void UpdateSelection()
    {
        if (modeRow == null || modeRow.IsDisposed) return;
        foreach (var c in Cards) c.DisplayTimer(selected);
        bool matches = selected != null && Cards.All(c => {
            var v = selected.For(c.D.Id);
            return v == null || v.Matches(c);
        }) && Cards.Any(c => selected.For(c.D.Id) != null);
        foreach (var pair in buttons)
        {
            pair.Value.Active = matches && pair.Key == selected;
            pair.Value.Invalidate();
        }
        if (quickModes != null)
            for (int i=0;i<modes.Count && i<quickModes.DropDownItems.Count;i++)
                ((ToolStripMenuItem)quickModes.DropDownItems[i]).Checked = matches && modes[i] == selected;
        Invalidate();
    }

    public void ManualEdit()
    {
        ClearReturn();
        hint = "";
        UpdateSelection();
    }

    void UseMode(SavedMode entry)
    {
        int count = 0;
        foreach (var c in Cards)
        {
            var v = entry.For(c.D.Id);
            if (v == null) continue;
            c.LoadMode(v);
            count++;
        }
        if (count == 0)
        {
            hint = "Bu modun ekranları bağlı değil.";
            if (!Visible && tray != null) tray.ShowBalloonTip(2500, "parlak i2", hint, ToolTipIcon.Info);
            Invalidate();
            return;
        }
        if (!applyingTimer) ClearReturn();
        selected = entry;
        hint = count == Cards.Count ? "" : count + " ekran değişti. Diğer ayarlar korundu.";
        if (!buttons.ContainsKey(entry)) FillModeRow();
        else UpdateSelection();
        if (!applyingTimer) Save();
    }

    void NameMode(SavedMode current)
    {
        if (current == null && Cards.Any(c => !c.light.Enabled))
        {
            MessageBox.Show(this, "Ekranların parlaklığı okunuyor. Birazdan tekrar dene.", "parlak i2");
            return;
        }
        using (var form = new ModeEditor(current, modes))
        {
            if (form.ShowDialog(this) != DialogResult.OK) return;
            if (current == null && Cards.Any(c => !c.light.Enabled))
            {
                MessageBox.Show(this, "Ekran bağlantısı değişti. Parlaklık okunduktan sonra tekrar dene.", "parlak i2");
                return;
            }
            string name = form.ModeName.Text.Trim();
            var edited = modes.ToList();
            var item = current == null ? SavedMode.Capture(name, Cards, null)
                : new SavedMode { Name = name, Screens = current.Screens };
            if (current != null) { item.Scheduled = current.Scheduled; item.StartMinute = current.StartMinute; item.EndMinute = current.EndMinute; }
            if (current == null) edited.Insert(0,item);
            else edited[edited.IndexOf(current)] = item;
            if (!Store(edited)) return;
            if (current == null) ClearReturn();
            if (current != null && current == window) window = item;
            if (current != null && current == priorSelection) priorSelection = item;
            if (current == null || selected == current) selected = item;
            hint = "";
            FillModeRow();
        }
    }

    void ReplaceMode(SavedMode item)
    {
        if (Cards.Any(c => !c.light.Enabled)) { MessageBox.Show(this, "Parlaklık henüz okunamadı.", "parlak i2"); return; }
        if (MessageBox.Show(this, "“" + item.Name + "” modu bağlı ekranların şu anki ayarlarıyla güncellensin mi?",
            "Modu güncelle", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var edited = modes.ToList();
        var updated = SavedMode.Capture(item.Name,Cards,item);
        edited[edited.IndexOf(item)] = updated;
        if (!Store(edited)) return;
        if (window == item) window = updated;
        ClearReturn();
        selected = updated;
        hint = "";
        FillModeRow();
    }

    void DeleteMode(SavedMode item)
    {
        if (MessageBox.Show(this,"“" + item.Name + "” modu silinsin mi? Ekran ayarları değişmeyecek.",
            "Modu sil",MessageBoxButtons.YesNo, MessageBoxIcon.Question,MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        var edited = modes.ToList();
        edited.Remove(item);
        if (!Store(edited)) return;
        if (window == item) { window = null; ClearReturn(); }
        if (selected == item) selected = null;
        hint = "";
        FillModeRow();
    }

    void Commands(ToolStripItemCollection items, SavedMode item)
    {
        items.Add("Adını değiştir", null, delegate { NameMode(item); });
        items.Add("Mevcut ayarlarla güncelle", null, delegate { ReplaceMode(item); });

    }

    void Popup(ContextMenuStrip menu, Control anchor)
    {
        menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((Action)delegate { menu.Dispose(); }); };
        menu.Show(anchor, new Point(0,anchor.Height));
    }

    void DeleteMenu(Chip anchor)
    {
        var menu = new ContextMenuStrip();
        foreach (var m in modes)
        {
            var item = m;
            var option = new ToolStripMenuItem(item.Name.Replace("&","&&"),null,delegate { DeleteMode(item); });
            option.Checked = item == selected;
            menu.Items.Add(option);
        }
        if (modes.Count == 0) menu.Items.Add("Kayıtlı mod yok").Enabled = false;
        Popup(menu,anchor);
    }

    void AllModes(Control anchor)
    {
        var menu = new ContextMenuStrip();
        foreach (var m in modes)
        {
            var entry = m;
            menu.Items.Add(entry.MenuLabel(), null, delegate { UseMode(entry); });
        }
        if (modes.Count > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            var edit = new ToolStripMenuItem("Modları düzenle");
            foreach (var m in modes)
            {
                var sub = new ToolStripMenuItem(m.MenuLabel());
                Commands(sub.DropDownItems,m);
                edit.DropDownItems.Add(sub);
            }
            menu.Items.Add(edit);
        }
        menu.Items.Add("Yeni mod kaydet", null, delegate { NameMode(null); });
        Popup(menu,anchor);
    }
}

partial class Home
{
    static bool CheckScheduleRules()
    {
        var old = ModeStore.Parse("[{\"Name\":\"Eski\",\"Screens\":{\"*\":{\"Brightness\":33,\"Power\":65,\"Mode\":2,\"Begin\":20,\"End\":7}}}]")[0];
        if (old.Scheduled || old.StartMinute != 1200 || old.For("*").Mode != 1) return false;
        var plan = ModeStore.Defaults();
        if (plan.Any(m => m.Scheduled)) return false;
        plan[0].Scheduled = plan[2].Scheduled = true;
        plan[0].StartMinute = 495;
        plan[0].EndMinute = 600;
        plan[2].StartMinute = 1320;
        plan[2].EndMinute = 420;
        plan = ModeStore.Parse(Json.Serialize(plan));
        var day = new DateTime(2026, 12, 18);
        if (ModeStore.ActiveAt(plan,day) != plan[2] || ModeStore.ActiveAt(plan,day.AddHours(7)) != null) return false;
        if (ModeStore.ActiveAt(plan,day.AddMinutes(495)) != plan[0]) return false;
        if (ModeStore.ValidateTime(plan,plan[1],600,1320,true) != "") return false;
        if (ModeStore.ValidateTime(plan,plan[1],400,500,true) == "") return false;
        if (ModeStore.ValidateTime(plan,plan[1],600,600,true) == "") return false;
        using (var dialog = new TimeEditor(plan[0],plan,false))
            if (dialog.From != 495 || dialog.Until != 600) return false;
        using (var h = new Home())
        {
            h.modes = plan;
            h.lastMinute = day.AddMinutes(494);
            foreach (var c in h.Cards) c.D.Driver = MonitorControl.Kind.Ddc;
            h.UseMode(plan[1]);
            h.CheckSchedule(day.AddMinutes(495));
            if (h.selected != plan[0] || h.Cards.Any(c => c.light.Value != 55 || !c.schedule.On || c.start.TimeText != "08:15")) return false;
            var updated = SavedMode.Capture("Yeni", h.Cards, plan[0]);
            if (!updated.Scheduled || updated.StartMinute != 495 || updated.EndMinute != 600) return false;
            h.CheckSchedule(day.AddHours(10));
            if (h.selected != plan[1] || h.Cards.Any(c => c.light.Value != 75)) return false;
            h.CheckSchedule(day.AddDays(1));
            if (h.selected != plan[2]) return false;
            h.UseMode(plan[0]);
            h.CheckSchedule(day.AddDays(1).AddHours(7));
            if (h.selected != plan[0]) return false;
        }
        return true;
    }

    // Exercise the same controls and JSON used in normal operation with hardware disabled.
    bool CheckModes()
    {
        if (!Test || Cards.Count == 0 || modes.Count != 3) return false;
        for (int i = 0; i < Cards.Count; ++i)
        {
            var card = Cards[i];
            card.D.Driver = MonitorControl.Kind.Ddc;
            card.light.Enabled = true;
            card.light.Value = 35 + i % 60;
            card.D.P.Power = 41 + i % 50;
            card.D.P.Mode = 1;
            card.D.P.Begin = 20;
            card.D.P.End = 6;
        }
        var saved = SavedMode.Capture("Akşam çalışması", Cards, null);
        var items = modes.ToList();
        items.Insert(0, saved);
        var loaded = ModeStore.Parse(Json.Serialize(items));
        if (ModeStore.NameOk(" ", loaded, null) || ModeStore.NameOk("  Akşam çalışması ", loaded, null)
            || !ModeStore.NameOk("Farklı", loaded, null)) return false;
        if (loaded[0].For("not-connected") != null || loaded[1].For("new") == null) return false;
        UseMode(loaded[1]);
        UseMode(loaded[3]);
        if (Cards.Any(c => c.light.Value != 25 || c.D.P.Power != 70 || c.D.P.Mode != 1)) return false;
        UseMode(loaded[0]);
        if (Cards.Any(c => !saved.For(c.D.Id).Matches(c))) return false;
        if (Cards[0].D.P.Begin != 20 || Cards[0].D.P.End != 6) return false;
        Cards[0].light.Value = 12;
        Cards[0].D.P.Power = 30;
        if (loaded[0].For(Cards[0].D.Id).Brightness != 35 || saved.For(Cards[0].D.Id).Power != 41) return false;
        var update = SavedMode.Capture("Yeni", Cards.Take(1), saved);
        if (update.Screens.Count != saved.Screens.Count || update.For(Cards[0].D.Id).Brightness != 12) return false;
        UseMode(loaded[0]);
        return Cards[0].light.Value == 35 && Cards[0].heat.Value == 41;
    }
}
