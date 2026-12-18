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
    public Dictionary<string, ScreenMode> Screens = new Dictionary<string, ScreenMode>();

    // Only built-in examples use a wildcard. User modes match stable Windows screen IDs.
    public ScreenMode For(string id)
    {
        ScreenMode entry;
        return Screens.TryGetValue(id, out entry) || Screens.TryGetValue("*", out entry) ? entry : null;
    }

    public static SavedMode Capture(string name, IEnumerable<Card> cards, SavedMode previous)
    {
        var result = new SavedMode { Name = name };
        if (previous != null)
            foreach (var pair in previous.Screens)
                if (pair.Key != "*") result.Screens.Add(pair.Key, pair.Value);
        foreach (var c in cards)
            result.Screens[c.D.Id] = ScreenMode.Read(c);
        return result;
    }

    public static SavedMode Example(string name, int brightness, int power, int enabled)
    {
        var item = new SavedMode { Name = name };
        item.Screens["*"] = new ScreenMode { Brightness = brightness, Power = power, Mode = enabled, Begin = 21, End = 7 };
        return item;
    }
}

static class ModeStore
{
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
        foreach (var m in data)
        {
            if (m == null || !NameOk(m.Name, Enumerable.Empty<SavedMode>(), null) || !names.Add(m.Name.Trim())
                || m.Screens == null || m.Screens.Count == 0 ||
                m.Screens.Any(i => String.IsNullOrEmpty(i.Key) || i.Value == null || !i.Value.Valid()))
                throw new InvalidDataException();
        }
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

partial class Card
{
    Chip startTime, endTime;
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
        startTime.Text = Hour(value.Begin);
        endTime.Text = Hour(value.End);
        if (!Home.Test) D.Apply();
        UpdateState();
        pendingMode = value.Brightness;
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
            chip.MouseUp += delegate(object sender, MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Right) EditMenu(entry, chip);
            };
            modeTips.SetToolTip(chip, entry.Name + "\nTıkla ve uygula · Sağ tıkla ve düzenle");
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
            quickModes.DropDownItems.Add(entry.Name.Replace("&","&&"), null, delegate { UseMode(entry); });
        }
    }

    public void UpdateSelection()
    {
        if (modeRow == null || modeRow.IsDisposed) return;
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
        selected = entry;
        hint = count == Cards.Count ? "" : count + " ekran değişti. Diğer ayarlar korundu.";
        if (!buttons.ContainsKey(entry)) FillModeRow();
        else UpdateSelection();
        Save();
    }

    void NameMode(SavedMode current)
    {
        if (current == null && Cards.Any(c => !c.light.Enabled))
        {
            MessageBox.Show(this, "Ekranların parlaklığı okunuyor. Birazdan tekrar dene.", "parlak i2");
            return;
        }
        using (var form = new Form())
        {
            form.Text = current == null ? "Yeni mod" : "Mod adını değiştir";
            form.ClientSize = new Size(406, 213);
            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.ShowInTaskbar = false;
            form.BackColor = Art.Bg;
            form.MaximizeBox = form.MinimizeBox = false;
            form.StartPosition = FormStartPosition.CenterParent;
            form.Controls.Add(new Label { Text = "Mod adı", Font = Art.F(17,true), ForeColor = Art.Text,
                Bounds = new Rectangle(20,16,360,27) });
            var input = new TextBox { Text = current == null ? "" : current.Name, MaxLength = 32,
                Font = Art.F(18), ForeColor = Art.Text, BackColor = Art.Panel, Bounds = new Rectangle(22,51,362,31) };
            form.Controls.Add(input);
            var info = new Label { Text = current == null ?
                "Bağlı tüm ekranların parlaklık, gece ışığı ve saat ayarları kaydedilecek." : "Ekran ayarları değişmeyecek.",
                Font = Art.F(14), ForeColor = Art.Muted, Bounds = new Rectangle(20,92,364,49) };
            form.Controls.Add(info);
            var cancel = new Chip(form,"Vazgeç",144,155,112,39, delegate { form.DialogResult = DialogResult.Cancel; });
            var ok = new Chip(form,"Kaydet",262,155,122,39,delegate {
                if (!ModeStore.NameOk(input.Text, modes, current))
                {
                    info.ForeColor = Art.Gold;
                    info.Text = "1–32 karakterlik, kullanılmayan bir ad gir.";
                    input.Focus();
                    return;
                }
                form.DialogResult = DialogResult.OK;
            });
            ok.Active = true;
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            form.Shown += delegate { input.Focus(); input.SelectAll(); };
            if (form.ShowDialog(this) != DialogResult.OK) return;
            if (current == null && Cards.Any(c => !c.light.Enabled))
            {
                MessageBox.Show(this, "Ekran bağlantısı değişti. Parlaklık okunduktan sonra tekrar dene.", "parlak i2");
                return;
            }
            string name = input.Text.Trim();
            var edited = modes.ToList();
            var item = current == null ? SavedMode.Capture(name, Cards, null)
                : new SavedMode { Name = name, Screens = current.Screens };
            if (current == null) edited.Insert(0,item);
            else edited[edited.IndexOf(current)] = item;
            if (!Store(edited)) return;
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
        if (selected == item) selected = null;
        hint = "";
        FillModeRow();
    }

    void Commands(ToolStripItemCollection items, SavedMode item)
    {
        items.Add("Adını değiştir", null, delegate { NameMode(item); });
        items.Add("Mevcut ayarlarla güncelle", null, delegate { ReplaceMode(item); });
        items.Add("Modu sil", null, delegate { DeleteMode(item); });
    }

    void Popup(ContextMenuStrip menu, Control anchor)
    {
        menu.Closed += delegate { if (IsHandleCreated) BeginInvoke((Action)delegate { menu.Dispose(); }); };
        menu.Show(anchor, new Point(0,anchor.Height));
    }

    void EditMenu(SavedMode item, Control anchor)
    {
        var menu = new ContextMenuStrip();
        Commands(menu.Items, item);
        Popup(menu,anchor);
    }

    void AllModes(Control anchor)
    {
        var menu = new ContextMenuStrip();
        foreach (var m in modes)
        {
            var entry = m;
            menu.Items.Add(entry.Name.Replace("&","&&"), null, delegate { UseMode(entry); });
        }
        if (modes.Count > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            var edit = new ToolStripMenuItem("Modları düzenle");
            foreach (var m in modes)
            {
                var sub = new ToolStripMenuItem(m.Name.Replace("&","&&"));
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
            card.D.P.Mode = 2;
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
