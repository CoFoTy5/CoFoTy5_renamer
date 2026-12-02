using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Cofoty5
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    // ------------------------------------------------------------------
    // 이름 변환 로직 (실패/해당 없음이면 null)
    // ------------------------------------------------------------------
    static class Ops
    {
        public static void Split(string name, out string stem, out string ext)
        {
            int i = name.LastIndexOf('.');
            if (i < 0) { stem = name; ext = ""; }
            else { stem = name.Substring(0, i); ext = name.Substring(i); }
        }

        public static string StripFront(string name, int n)
        {
            string stem, ext; Split(name, out stem, out ext);
            if (n <= 0 || n >= stem.Length) return null;
            return stem.Substring(n) + ext;
        }

        public static string StripBack(string name, int n)
        {
            string stem, ext; Split(name, out stem, out ext);
            if (n <= 0 || n >= stem.Length) return null;
            return stem.Substring(0, stem.Length - n) + ext;
        }

        public static string Replace(string name, string a, string b)
        {
            if (string.IsNullOrEmpty(a) || name.IndexOf(a, StringComparison.Ordinal) < 0) return null;
            return name.Replace(a, b);
        }

        public static string Prefix(string name, string s)
        {
            return string.IsNullOrEmpty(s) ? null : s + name;
        }

        public static string Suffix(string name, string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string stem, ext; Split(name, out stem, out ext);
            return stem + s + ext;
        }

        public static string ClearName(string name)
        {
            string stem, ext; Split(name, out stem, out ext);
            return ext;
        }

        public static string DigitsOnly(string name)
        {
            string stem, ext; Split(name, out stem, out ext);
            string d = Regex.Replace(stem, "[^0-9]", "");
            return d.Length > 0 ? d + ext : null;
        }

        public static string PadDigits(string name, int width)
        {
            string stem, ext; Split(name, out stem, out ext);
            string s = Regex.Replace(stem, "[0-9]+", delegate (Match m) { return m.Value.PadLeft(width, '0'); });
            return s + ext;
        }

        public static string Number(string name, int num, int width, bool front)
        {
            string stem, ext; Split(name, out stem, out ext);
            string s = num.ToString().PadLeft(width, '0');
            return front ? s + stem + ext : stem + s + ext;
        }

        public static string DeleteExt(string name)
        {
            string stem, ext; Split(name, out stem, out ext);
            return ext.Length > 0 ? stem : null;
        }

        public static string AddExt(string name, string ext)
        {
            ext = (ext ?? "").Trim();
            if (ext.Length == 0) return null;
            if (!ext.StartsWith(".")) ext = "." + ext;
            return name + ext;
        }

        public static string ChangeExt(string name, string ext)
        {
            ext = (ext ?? "").Trim();
            if (ext.Length > 0 && !ext.StartsWith(".")) ext = "." + ext;
            string stem, e2; Split(name, out stem, out e2);
            return stem + ext;
        }

        public static int NatCmp(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    int si = i, sj = j;
                    while (i < a.Length && char.IsDigit(a[i])) i++;
                    while (j < b.Length && char.IsDigit(b[j])) j++;
                    string na = a.Substring(si, i - si).TrimStart('0');
                    string nb = b.Substring(sj, j - sj).TrimStart('0');
                    if (na.Length != nb.Length) return na.Length - nb.Length;
                    int c = string.CompareOrdinal(na, nb);
                    if (c != 0) return c;
                }
                else
                {
                    int c = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i) - (b.Length - j);
        }
    }

    // ------------------------------------------------------------------
    // 목록 항목 / 실제 파일 변경
    // ------------------------------------------------------------------
    class Item
    {
        public string Dir, Name, NewName, NewDir;

        public Item(string fullPath)
        {
            Dir = Path.GetDirectoryName(fullPath);
            Name = Path.GetFileName(fullPath);
            NewName = Name;
            NewDir = Dir;
        }

        public string Src { get { return Path.Combine(Dir, Name); } }
        public string Dst { get { return Path.Combine(NewDir, NewName); } }
        public bool Changed
        {
            get { return Name != NewName || !string.Equals(Dir, NewDir, StringComparison.OrdinalIgnoreCase); }
        }
    }

    class St
    {
        public Item It;
        public string N, D;
        public St(Item it) { It = it; N = it.NewName; D = it.NewDir; }
    }

    static class Renamer
    {
        public static List<string> Check(List<Item> items)
        {
            var problems = new List<string>();
            var plan = items.Where(it => it.Changed).ToList();
            var sources = new HashSet<string>(plan.Select(it => it.Src), StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            char[] bad = Path.GetInvalidFileNameChars();
            foreach (var it in plan)
            {
                string n = it.NewName;
                string stem, ext;
                if (string.IsNullOrEmpty(n)) { problems.Add("이름이 비어 있음: " + it.Name); continue; }
                Ops.Split(n, out stem, out ext);
                if (n == "." || n == ".." || stem.Length == 0) { problems.Add("이름이 비어 있음: " + it.Name); continue; }
                if (n.IndexOfAny(bad) >= 0 || n != n.TrimEnd(' ', '.')) { problems.Add("사용할 수 없는 이름: " + n); continue; }
                string dst = it.Dst;
                if (!seen.Add(dst)) problems.Add("중복되는 새 이름: " + dst);
                if ((File.Exists(dst) || Directory.Exists(dst)) && !sources.Contains(dst)) problems.Add("이미 존재하는 파일: " + dst);
            }
            return problems;
        }

        // 임시 이름을 거치는 2단계 변경 (교환/순환 충돌 방지). 성공 시 null, 실패 시 오류 메시지.
        public static string Apply(List<Item> items, out int count)
        {
            var plan = items.Where(it => it.Changed).ToList();
            var done = new List<KeyValuePair<Item, string>>();
            var finished = new List<Item>();
            count = 0;
            try
            {
                foreach (var it in plan)
                {
                    string tmp = Path.Combine(it.Dir, ".__dn_" + Guid.NewGuid().ToString("N"));
                    File.Move(it.Src, tmp);
                    done.Add(new KeyValuePair<Item, string>(it, tmp));
                }
                foreach (var kv in done)
                {
                    Directory.CreateDirectory(kv.Key.NewDir);
                    File.Move(kv.Value, kv.Key.Dst);
                    finished.Add(kv.Key);
                }
            }
            catch (Exception ex)
            {
                foreach (var kv in done)
                {
                    try
                    {
                        if (finished.Contains(kv.Key)) File.Move(kv.Key.Dst, kv.Key.Src);
                        else if (File.Exists(kv.Value)) File.Move(kv.Value, kv.Key.Src);
                    }
                    catch { }
                }
                return ex.Message;
            }
            foreach (var it in plan) { it.Dir = it.NewDir; it.Name = it.NewName; }
            count = plan.Count;
            return null;
        }
    }

    // ------------------------------------------------------------------
    // 테마 (Cofoty5 GIF-Maker와 같은 밝게/중간/어둡게)
    // ------------------------------------------------------------------
    class Theme
    {
        public Color Bg, Panel, Panel2, Line, Text, Muted, Hover, Accent, Accent2, ListBg, HeadBg, Sel, Grid, Dup;

        static Color C(string h) { return ColorTranslator.FromHtml(h); }

        public static readonly Theme Light = new Theme
        {
            Bg = C("#eceef2"), Panel = C("#ffffff"), Panel2 = C("#f5f6f8"), Line = C("#d7dae0"), Text = C("#1d2027"),
            Muted = C("#6a7180"), Hover = C("#fff1ea"), Accent = C("#e2682a"), Accent2 = C("#c9561c"),
            ListBg = C("#ffffff"), HeadBg = C("#f1f2f5"), Sel = C("#fde2d2"), Grid = C("#e8eaee"), Dup = C("#f6cfcf")
        };

        public static readonly Theme Mid = new Theme
        {
            Bg = C("#c4d3d1"), Panel = C("#e3ecea"), Panel2 = C("#d6e2e0"), Line = C("#9fb4b1"), Text = C("#1b2a29"),
            Muted = C("#4f6664"), Hover = C("#f1e4d8"), Accent = C("#d4602a"), Accent2 = C("#b84f1f"),
            ListBg = C("#e3ecea"), HeadBg = C("#d1deda"), Sel = C("#a9c9c4"), Grid = C("#c9d9d6"), Dup = C("#e8b4ac")
        };

        public static readonly Theme Dark = new Theme
        {
            Bg = C("#2a2d33"), Panel = C("#33373e"), Panel2 = C("#3c414a"), Line = C("#4d535e"), Text = C("#e8eaee"),
            Muted = C("#a9afbb"), Hover = C("#4b525d"), Accent = C("#d9733f"), Accent2 = C("#bf602f"),
            ListBg = C("#31353c"), HeadBg = C("#3c414a"), Sel = C("#4f5d70"), Grid = C("#40454e"), Dup = C("#6e3b3b")
        };
    }

    // 포커스를 가져가지 않는 평면 버튼 (목록의 키 입력이 유지되도록)
    class Btn : Button
    {
        public string Role = "sec";
        public bool On;
        public int Glyph;

        public Btn(string text, string role)
        {
            Text = text;
            Role = role;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            Font = role == "pri" ? MainForm.UiBold : MainForm.UiFont;
            Margin = Padding.Empty;
            Padding = Padding.Empty;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            FlatAppearance.BorderSize = 1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Glyph == 0) return;
            int cx = Width / 2, cy = Height / 2;
            using (var p = new Pen(ForeColor, 2f))
            {
                e.Graphics.DrawLine(p, cx - 3, cy, cx + 3, cy);
                if (Glyph == 2) e.Graphics.DrawLine(p, cx, cy - 3, cx, cy + 3);
            }
        }

        public void Restyle(Theme t)
        {
            Color bg, fg, bd, hv;
            if (On || Role == "pri") { bg = t.Accent; fg = Color.White; bd = t.Accent; hv = t.Accent2; }
            else if (Role == "warn")
            {
                bg = ColorTranslator.FromHtml("#9aa0aa"); fg = ColorTranslator.FromHtml("#111111");
                bd = ColorTranslator.FromHtml("#6e747e"); hv = ColorTranslator.FromHtml("#8a909b");
            }
            else if (Role == "acc") { bg = t.Hover; fg = t.Text; bd = t.Accent; hv = t.Panel2; }
            else { bg = t.Panel2; fg = t.Text; bd = t.Line; hv = t.Hover; }
            BackColor = bg;
            ForeColor = fg;
            FlatAppearance.BorderColor = bd;
            FlatAppearance.MouseOverBackColor = hv;
            FlatAppearance.MouseDownBackColor = hv;
        }
    }

    class NoFocusCheck : CheckBox
    {
        public NoFocusCheck()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
        }
    }

    class DbListView : ListView
    {
        public DbListView() { DoubleBuffered = true; }
    }

    // ------------------------------------------------------------------
    // 입력 대화상자
    // ------------------------------------------------------------------
    class Prompt : Form
    {
        readonly List<Control> inputs = new List<Control>();

        public static string[] Ask(Form owner, Theme t, string title, string[] labels, string[] defaults, string[][] options)
        {
            using (var f = new Prompt(t, title, labels, defaults, options))
            {
                if (f.ShowDialog(owner) != DialogResult.OK) return null;
                return f.inputs.Select(c => GetVal(c)).ToArray();
            }
        }

        static string GetVal(Control c)
        {
            var nud = c as NumericUpDown;
            if (nud != null)
            {
                decimal v;
                if (!decimal.TryParse(nud.Text, out v)) v = nud.Value;
                v = Math.Max(nud.Minimum, Math.Min(nud.Maximum, v));
                return ((int)v).ToString();
            }
            return c is ComboBox ? ((ComboBox)c).Text : c.Text;
        }

        Prompt(Theme t, string title, string[] labels, string[] defaults, string[][] options)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = t.Bg;
            Font = MainForm.UiFont;
            int y = 12;
            for (int i = 0; i < labels.Length; i++)
            {
                var lb = new Label();
                lb.Text = labels[i];
                lb.AutoSize = false;
                lb.TextAlign = ContentAlignment.MiddleRight;
                lb.ForeColor = t.Muted;
                lb.BackColor = t.Bg;
                lb.SetBounds(8, y, 92, 22);
                Controls.Add(lb);
                Control inp;
                if (options != null && options[i] != null && options[i].Length == 1 && options[i][0].StartsWith("#"))
                {
                    var mm = options[i][0].Substring(1).Split(',');
                    var nud = new NumericUpDown();
                    nud.Minimum = int.Parse(mm[0]);
                    nud.Maximum = int.Parse(mm[1]);
                    int dv;
                    if (!int.TryParse(defaults[i], out dv)) dv = (int)nud.Minimum;
                    nud.Value = Math.Max(nud.Minimum, Math.Min(nud.Maximum, dv));
                    nud.BackColor = t.Panel;
                    nud.ForeColor = t.Text;
                    nud.TextAlign = HorizontalAlignment.Center;
                    inp = nud;
                }
                else if (options != null && options[i] != null)
                {
                    var cb = new ComboBox();
                    cb.DropDownStyle = ComboBoxStyle.DropDownList;
                    cb.Items.AddRange(options[i]);
                    cb.SelectedItem = defaults[i];
                    if (cb.SelectedIndex < 0) cb.SelectedIndex = 0;
                    inp = cb;
                }
                else
                {
                    var tb = new TextBox();
                    tb.Text = defaults[i];
                    tb.BackColor = t.Panel;
                    tb.ForeColor = t.Text;
                    tb.BorderStyle = BorderStyle.FixedSingle;
                    inp = tb;
                }
                inp.SetBounds(106, y, inp is NumericUpDown ? 64 : 150, 22);
                Controls.Add(inp);
                inputs.Add(inp);
                y += 28;
            }
            var ok = new Btn("확인", "pri");
            ok.SetBounds(46, y + 6, 70, 24);
            ok.DialogResult = DialogResult.OK;
            ok.Restyle(t);
            var cancel = new Btn("취소", "sec");
            cancel.SetBounds(124, y + 6, 70, 24);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Restyle(t);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ClientSize = new Size(268, y + 40);
            Shown += delegate
            {
                if (inputs.Count > 0)
                {
                    inputs[0].Focus();
                    var tb0 = inputs[0] as TextBox;
                    if (tb0 != null) tb0.SelectAll();
                }
            };
        }
    }

    // ------------------------------------------------------------------
    // 메인 창
    // ------------------------------------------------------------------
    static class Cfg
    {
        static string FilePath
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cofoty5", "Renamer", "settings.ini");
            }
        }

        public static Dictionary<string, string> Load()
        {
            var d = new Dictionary<string, string>();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
            }
            catch { }
            return d;
        }

        public static void Save(Dictionary<string, string> d)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, d.Select(kv => kv.Key + "=" + kv.Value).ToArray());
            }
            catch { }
        }
    }

    class ConfirmDlg : Form
    {
        public static bool Ask(Form owner, Theme t, string title, string msg, string okText)
        {
            using (var f = new ConfirmDlg(t, title, msg, okText)) return f.ShowDialog(owner) == DialogResult.OK;
        }

        ConfirmDlg(Theme t, string title, string msg, string okText)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = t.Bg;
            Font = MainForm.UiFont;
            int h = TextRenderer.MeasureText(msg, MainForm.UiFont, new Size(292, 2000), TextFormatFlags.WordBreak).Height + 4;
            var lb = new Label();
            lb.Text = msg;
            lb.ForeColor = t.Text;
            lb.AutoSize = false;
            lb.SetBounds(14, 14, 292, h);
            Controls.Add(lb);
            int y = 14 + h + 14;
            var ok = new Btn(okText, "pri");
            ok.SetBounds(146, y, 76, 26);
            ok.DialogResult = DialogResult.OK;
            ok.Restyle(t);
            var cancel = new Btn("취소", "sec");
            cancel.SetBounds(230, y, 76, 26);
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Restyle(t);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ClientSize = new Size(320, y + 26 + 12);
        }
    }

    class Row
    {
        public Control C;
        public int H, Before, After;
        public Grp G;
        public bool Body;
    }

    class Grp
    {
        public int Index;
        public bool Manual, Auto, Foldable;
        public Btn Fold;
        public bool Collapsed { get { return Manual || Auto; } }
    }

    class MainForm : Form
    {
        public static readonly Font UiFont = new Font("Malgun Gothic", 8f);
        public static readonly Font UiBold = new Font("Malgun Gothic", 8f, FontStyle.Bold);

        const int SideW = 118, BtnH = 21;
        const string Version = "1.2.0";
        const string LinkUrl = "https://cft5.pages.dev/";

        Theme T = Theme.Light;
        readonly List<Item> items = new List<Item>();
        readonly List<List<St>> undo = new List<List<St>>();
        readonly List<List<St>> redo = new List<List<St>>();

        Panel side, bot, listHost;
        DbListView lv;
        Panel statusBar;
        Label status, lblEmpty, gear;
        NoFocusCheck chkAuto;
        Btn selAll, reorderBtn;
        readonly List<Btn> btns = new List<Btn>();
        readonly List<Panel> panels = new List<Panel>();
        readonly List<Panel> seps = new List<Panel>();
        readonly List<Row> topRows = new List<Row>();
        readonly List<Row> botRows = new List<Row>();
        readonly List<Grp> groups = new List<Grp>();

        bool allMode, reorderOn, inRefresh, rememberWin = true;
        int lastCount = 5;
        int[] dragIds;
        List<St> dragBefore;
        int thumbPx;
        readonly Dictionary<string, Bitmap> thumbCache = new Dictionary<string, Bitmap>();
        readonly HashSet<string> thumbLoading = new HashSet<string>();
        readonly HashSet<Item> dupHi = new HashSet<Item>();
        ContextMenuStrip sortMenu, thumbMenu;
        static readonly int[] ThumbSizes = { 0, 72, 144, 252 };

        public MainForm()
        {
            AutoScaleMode = AutoScaleMode.None;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Text = "Cofoty5 Renamer";
            Font = UiFont;
            KeyPreview = true;
            StartPosition = FormStartPosition.CenterScreen;
            BuildUi();
            var cfg = Cfg.Load();
            string cv;
            cfg.TryGetValue("theme", out cv);
            ApplyTheme(cv == "1" ? Theme.Mid : cv == "2" ? Theme.Dark : Theme.Light);
            rememberWin = !cfg.TryGetValue("remember", out cv) || cv != "0";
            if (cfg.TryGetValue("auto", out cv)) chkAuto.Checked = cv != "0";
            int cnt0;
            if (cfg.TryGetValue("count", out cv) && int.TryParse(cv, out cnt0) && cnt0 > 0) lastCount = cnt0;
            int th0;
            if (cfg.TryGetValue("thumb", out cv) && int.TryParse(cv, out th0) && Array.IndexOf(ThumbSizes, th0) > 0) SetThumb(th0);
            Status("파일을 끌어다 놓으세요.");

            int topAll = TopHeight(new bool[groups.Count]);
            ClientSize = new Size(360, topAll + bot.Height + statusBar.Height);
            if (rememberWin) RestoreWindow(cfg);
            FormClosing += delegate { SaveSettings(); };
            Load += delegate
            {
                var all = new bool[groups.Count];
                for (int i = 0; i < all.Length; i++) all[i] = groups[i].Foldable;
                int minClient = TopHeight(all) + bot.Height + statusBar.Height;
                MinimumSize = new Size(300, minClient + (Height - ClientSize.Height));
                Relayout();
            };
            Resize += delegate { Relayout(); };
            KeyDown += OnFormKeyDown;
        }

        // ---------------- UI 구성 ----------------
        Btn MkBtn(string text, Action act, string role)
        {
            var b = new Btn(text, role);
            if (act != null) b.Click += delegate { act(); };
            btns.Add(b);
            return b;
        }

        Panel MkPanel()
        {
            var p = new Panel();
            panels.Add(p);
            return p;
        }

        Row AddTop(Control c, int h, int before, int after, Grp g, bool body)
        {
            side.Controls.Add(c);
            var r = new Row { C = c, H = h, Before = before, After = after, G = g, Body = body };
            topRows.Add(r);
            return r;
        }

        Btn One(string text, Action act, string role, int h, Grp g, bool body)
        {
            var b = MkBtn(text, act, role);
            AddTop(b, h, 0, 1, g, body);
            return b;
        }

        void Sep(int pad)
        {
            var p = new Panel();
            p.Height = 1;
            seps.Add(p);
            AddTop(p, 1, pad, pad, null, false);
        }

        Panel Split(params Btn[] bs)
        {
            var p = MkPanel();
            foreach (var b in bs) p.Controls.Add(b);
            p.Resize += delegate
            {
                int w = p.ClientSize.Width, h = p.ClientSize.Height, n = bs.Length;
                for (int i = 0; i < n; i++)
                {
                    int x0 = w * i / n, x1 = w * (i + 1) / n;
                    bs[i].SetBounds(x0 + (i == 0 ? 0 : 1), 0, x1 - x0 - (i == 0 ? 0 : 1) - (i == n - 1 ? 0 : 1), h);
                }
            };
            return p;
        }

        void Pair(string t1, Action a1, string t2, Action a2, int h, string role)
        {
            AddTop(Split(MkBtn(t1, a1, role), MkBtn(t2, a2, role)), h, 0, 1, null, false);
        }

        void BuildGroup(string headText, Action headAct, string[] texts, Action[] acts, bool foldable)
        {
            var g = new Grp { Index = groups.Count, Foldable = foldable };
            groups.Add(g);
            var head = MkBtn(headText, headAct, "sec");
            Btn fold = null;
            var hp = MkPanel();
            if (foldable)
            {
                fold = MkBtn("", null, "sec");
                fold.Glyph = 1;
                fold.Click += delegate { ToggleGroup(g); };
                g.Fold = fold;
                hp.Controls.Add(fold);
            }
            hp.Controls.Add(head);
            hp.Resize += delegate
            {
                head.SetBounds(0, 0, hp.ClientSize.Width, hp.ClientSize.Height);
                if (fold != null)
                {
                    fold.SetBounds(2, 1, 13, hp.ClientSize.Height - 2);
                    fold.BringToFront();
                }
            };
            AddTop(hp, BtnH, 0, 1, null, false);
            for (int i = 0; i < texts.Length; i++) One(texts[i], acts[i], "sec", BtnH, g, true);
        }

        void BuildUi()
        {
            // 목록 영역 (먼저 추가 = Fill이 마지막에 배치됨)
            listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.Padding = new Padding(2, 5, 5, 3);
            Controls.Add(listHost);

            lv = new DbListView();
            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.FullRowSelect = true;
            lv.MultiSelect = true;
            lv.HideSelection = false;
            lv.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lv.OwnerDraw = true;
            lv.BorderStyle = BorderStyle.FixedSingle;
            lv.Font = UiFont;
            lv.Columns.Add("Old Name", 120);
            lv.Columns.Add("New Name", 120);
            lv.SmallImageList = new ImageList { ImageSize = new Size(1, 20) };
            lv.DrawColumnHeader += DrawHeader;
            lv.DrawItem += delegate (object s, DrawListViewItemEventArgs e) { if (lv.View != View.Details) e.DrawDefault = true; };
            lv.DrawSubItem += DrawSub;
            lv.SizeChanged += delegate { FitColumns(); PlaceEmpty(); };
            lv.SelectedIndexChanged += delegate
            {
                if (!inRefresh && allMode && lv.SelectedIndices.Count > 0) SetAll(false);
            };
            lv.DoubleClick += delegate { EditSelected(); };
            lv.KeyDown += OnListKeyDown;
            lv.MouseDown += OnListMouseDown;
            lv.MouseMove += OnListMouseMove;
            lv.MouseUp += OnListMouseUp;
            listHost.Controls.Add(lv);

            lblEmpty = new Label();
            lblEmpty.Text = "파일을 끌어다 놓으세요";
            lblEmpty.AutoSize = true;
            lv.Controls.Add(lblEmpty);

            // 왼쪽 버튼 열
            side = new Panel();
            side.Dock = DockStyle.Left;
            side.Width = SideW;
            Controls.Add(side);

            statusBar = new Panel();
            statusBar.Dock = DockStyle.Bottom;
            statusBar.Height = 24;
            Controls.Add(statusBar);

            status = new Label();
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Padding = new Padding(6, 0, 0, 0);
            status.Text = "파일을 끌어다 놓으세요.";
            statusBar.Controls.Add(status);

            gear = new Label();
            gear.Dock = DockStyle.Right;
            gear.Width = 24;
            gear.Text = "\u2699";
            gear.Font = new Font("Segoe UI Symbol", 10f);
            gear.TextAlign = ContentAlignment.MiddleCenter;
            gear.Cursor = Cursors.Hand;
            gear.Click += delegate { ShowAbout(); };
            statusBar.Controls.Add(gear);

            var ssep = new Panel();
            ssep.Height = 1;
            ssep.Dock = DockStyle.Top;
            seps.Add(ssep);
            statusBar.Controls.Add(ssep);

            // 하단 고정 영역
            bot = new Panel();
            bot.Dock = DockStyle.Bottom;
            side.Controls.Add(bot);

            // ----- 상단 버튼들 -----
            Pair("파일 +", AddFiles, "폴더 +", AddFolder, BtnH, "sec");
            Sep(3);
            One("모두 되돌리기", RevertAll, "warn", 31, null, false);
            Pair("취소", Undo, "재실행", Redo, BtnH, "sec");
            Sep(10);

            BuildGroup("문자열 바꾸기", FReplace,
                new[] { "앞부터 지우기", "뒤부터 지우기" }, new Action[] { FStripFront, FStripBack }, false);
            Sep(3);
            BuildGroup("앞이름 붙이기", FPrefix, new[] { "뒷이름 붙이기" }, new Action[] { FSuffix }, false);
            Sep(3);
            BuildGroup("이름 지우기", delegate { RunOp((n, k) => Ops.ClearName(n), "이름 지우기"); },
                new[] { "숫자만 남기기", "자리수 맞추기", "번호 붙이기" },
                new Action[]
                {
                    delegate { RunOp((n, k) => Ops.DigitsOnly(n), "숫자만 남기기"); },
                    FPad, FNumber
                }, false);
            Sep(3);
            BuildGroup("확장자 변경", FChangeExt,
                new[] { "확장자 삭제", "확장자 추가" },
                new Action[] { delegate { RunOp((n, k) => Ops.DeleteExt(n), "확장자 삭제"); }, FAddExt }, true);
            Sep(3);
            selAll = One("모두 선택", SelectAllToggle, "sec", 40, null, false);
            reorderBtn = One("직접순서변경", ToggleReorder, "acc", BtnH, null, false);
            Pair("↑ 위", delegate { MoveSel(-1); }, "아래 ↓", delegate { MoveSel(1); }, BtnH, "sec");
            Btn bSort = null, bThumb = null;
            bSort = MkBtn("정렬", delegate { sortMenu.Show(bSort, new Point(0, bSort.Height)); }, "sec");
            bThumb = MkBtn("썸네일", delegate { thumbMenu.Show(bThumb, new Point(0, bThumb.Height)); }, "sec");
            AddTop(Split(bSort, bThumb), BtnH, 0, 1, null, false);

            // ----- 하단 버튼들 -----
            AddBot(NewSep(), 1, 3, 3);
            AddBot(MkBtn("실제 파일 변경", RealRename, "pri"), 40, 0, 1);
            chkAuto = new NoFocusCheck();
            chkAuto.Text = "자동목록비우기";
            chkAuto.Checked = true;
            chkAuto.AutoSize = false;
            chkAuto.Font = UiFont;
            AddBot(chkAuto, 20, 0, 0);
            AddBot(MkBtn("목록비우기", ClearList, "sec"), BtnH, 0, 3);
            int bh = 0;
            foreach (var r in botRows) bh += r.Before + r.H + r.After;
            bot.Height = bh;
            side.Resize += delegate { LayoutBot(); LayoutSide(); };

            BuildMenus();

            // 드래그 앤 드롭 (파일/폴더)
            foreach (Control c in new Control[] { this, side, bot, listHost, lv, lblEmpty, statusBar, status })
                HookDrop(c);
        }

        Panel NewSep()
        {
            var p = new Panel();
            p.Height = 1;
            seps.Add(p);
            return p;
        }

        void AddBot(Control c, int h, int before, int after)
        {
            bot.Controls.Add(c);
            botRows.Add(new Row { C = c, H = h, Before = before, After = after });
        }

        void LayoutBot()
        {
            int y = 0, w = bot.ClientSize.Width - 4;
            foreach (var r in botRows)
            {
                y += r.Before;
                r.C.SetBounds(2, y, w, r.H);
                y += r.H + r.After;
            }
        }

        // ---------------- 접기 / 높이에 따른 자동 접기 ----------------
        int TopHeight(bool[] collapsed)
        {
            int y = 0;
            foreach (var r in topRows)
            {
                if (r.Body && collapsed[r.G.Index]) continue;
                y += r.Before + r.H + r.After;
            }
            return y;
        }

        void LayoutSide()
        {
            int y = 0, w = side.ClientSize.Width - 4;
            foreach (var r in topRows)
            {
                bool vis = !(r.Body && r.G.Collapsed);
                r.C.Visible = vis;
                if (!vis) continue;
                y += r.Before;
                r.C.SetBounds(2, y, w, r.H);
                y += r.H + r.After;
            }
        }

        void Relayout()
        {
            if (groups.Count == 0 || bot == null) return;
            LayoutBot();
            int avail = ClientSize.Height - statusBar.Height;
            foreach (var g in groups) g.Auto = false;
            var flags = new bool[groups.Count];
            while (true)
            {
                for (int i = 0; i < flags.Length; i++) flags[i] = groups[i].Manual || groups[i].Auto;
                if (TopHeight(flags) + bot.Height <= avail) break;
                int idx = -1;
                for (int i = groups.Count - 1; i >= 0; i--) if (!flags[i] && groups[i].Foldable) { idx = i; break; }
                if (idx < 0) break;
                groups[idx].Auto = true;
            }
            foreach (var g in groups) if (g.Fold != null) { g.Fold.Glyph = g.Collapsed ? 2 : 1; g.Fold.Invalidate(); }
            LayoutSide();
        }

        void ToggleGroup(Grp g)
        {
            if (g.Auto && !g.Manual)
            {
                Status("창 높이를 늘리면 펼쳐집니다.");
                return;
            }
            g.Manual = !g.Manual;
            Relayout();
        }

        // ---------------- 테마 ----------------
        void ApplyTheme(Theme t)
        {
            T = t;
            BackColor = t.Bg;
            side.BackColor = t.Bg;
            bot.BackColor = t.Bg;
            listHost.BackColor = t.Bg;
            foreach (var p in panels) p.BackColor = t.Bg;
            foreach (var s in seps) s.BackColor = t.Line;
            status.BackColor = t.Bg;
            status.ForeColor = t.Muted;
            statusBar.BackColor = t.Bg;
            gear.BackColor = t.Bg;
            gear.ForeColor = t.Muted;
            chkAuto.BackColor = t.Bg;
            chkAuto.ForeColor = t.Text;
            lv.BackColor = t.ListBg;
            lv.ForeColor = t.Text;
            lblEmpty.BackColor = t.ListBg;
            lblEmpty.ForeColor = t.Muted;
            foreach (var b in btns) b.Restyle(t);
            lv.Invalidate();
        }

        // ---------------- 목록 그리기 (테마 색 + 격자선) ----------------
        void DrawHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (var br = new SolidBrush(T.HeadBg)) e.Graphics.FillRectangle(br, e.Bounds);
            var tr = new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, e.Header.Text, UiBold, tr, T.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (var pen = new Pen(T.Line))
            {
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            }
        }

        void DrawSub(object sender, DrawListViewSubItemEventArgs e)
        {
            Rectangle b = e.Bounds;
            if (e.ColumnIndex == 0) b = new Rectangle(b.X, b.Y, lv.Columns[0].Width, b.Height);
            Item it = e.ItemIndex >= 0 && e.ItemIndex < items.Count ? items[e.ItemIndex] : null;
            bool sel = e.Item.Selected;
            Color bg = sel ? T.Sel : (it != null && dupHi.Contains(it) ? T.Dup : T.ListBg);
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, b);
            int tx = b.X + 5;
            if (e.ColumnIndex == 0 && thumbPx > 0 && it != null)
            {
                int side = Math.Max(16, Math.Min(thumbPx, b.Width - 12));
                var box = new Rectangle(b.X + 4, b.Y + (b.Height - side) / 2, side, side);
                Bitmap tb = GetThumb(it);
                if (tb != null)
                {
                    float k = (float)side / thumbPx;
                    int dw = Math.Max(1, (int)(tb.Width * k)), dh = Math.Max(1, (int)(tb.Height * k));
                    e.Graphics.DrawImage(tb, box.X + (side - dw) / 2, box.Y + (side - dh) / 2, dw, dh);
                }
                else
                    using (var pen = new Pen(T.Line)) e.Graphics.DrawRectangle(pen, box.X, box.Y, box.Width - 1, box.Height - 1);
                tx = b.X + side + 9;
            }
            var tr = new Rectangle(tx, b.Y, Math.Max(0, b.Right - tx - 3), b.Height);
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, lv.Font, tr, T.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (var pen = new Pen(T.Grid))
                e.Graphics.DrawLine(pen, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1);
            if (e.ColumnIndex == 0)
                using (var pen2 = new Pen(T.Line))
                    e.Graphics.DrawLine(pen2, b.Right - 1, b.Top, b.Right - 1, b.Bottom);
        }

        void FitColumns()
        {
            int w = lv.ClientSize.Width;
            if (w <= 0) return;
            int c0 = w / 2;
            if (thumbPx > 0) c0 = Math.Min(w - 70, w / 2 + thumbPx / 2 + 10);
            int c1 = w - c0;
            if (lv.Columns[0].Width != c0) lv.Columns[0].Width = c0;
            if (lv.Columns[1].Width != c1) lv.Columns[1].Width = c1;
        }

        void PlaceEmpty()
        {
            if (lblEmpty == null) return;
            lblEmpty.Visible = items.Count == 0;
            lblEmpty.Location = new Point(Math.Max(0, (lv.ClientSize.Width - lblEmpty.Width) / 2),
                                          Math.Max(0, (lv.ClientSize.Height - lblEmpty.Height) / 2));
        }

        void RestoreWindow(Dictionary<string, string> cfg)
        {
            string v;
            if (cfg.TryGetValue("fold", out v))
                foreach (var t in v.Split(','))
                {
                    int gi;
                    if (int.TryParse(t, out gi) && gi >= 0 && gi < groups.Count && groups[gi].Foldable) groups[gi].Manual = true;
                }
            if (!cfg.TryGetValue("win", out v)) return;
            var p = v.Split(',');
            int x, y, w, h;
            if (p.Length < 4 || !int.TryParse(p[0], out x) || !int.TryParse(p[1], out y)
                || !int.TryParse(p[2], out w) || !int.TryParse(p[3], out h)) return;
            if (w < 200 || h < 200) return;
            var probe = new Rectangle(x, y, Math.Min(w, 120), Math.Min(h, 40));
            if (!Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(probe))) return;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(x, y, w, h);
            if (p.Length > 4 && p[4] == "1") WindowState = FormWindowState.Maximized;
        }

        void SaveSettings()
        {
            var d = new Dictionary<string, string>();
            d["theme"] = T == Theme.Light ? "0" : T == Theme.Mid ? "1" : "2";
            d["remember"] = rememberWin ? "1" : "0";
            d["auto"] = chkAuto.Checked ? "1" : "0";
            d["thumb"] = thumbPx.ToString();
            d["count"] = lastCount.ToString();
            if (rememberWin)
            {
                var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                d["win"] = r.X + "," + r.Y + "," + r.Width + "," + r.Height + "," + (WindowState == FormWindowState.Maximized ? "1" : "0");
                d["fold"] = string.Join(",", groups.Where(g => g.Manual).Select(g => g.Index.ToString()).ToArray());
            }
            Cfg.Save(d);
        }

        void ShowAbout()
        {
            using (var f = new Form())
            {
                f.Text = "정보 / 설정";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.Font = UiFont;
                f.ClientSize = new Size(280, 190);

                var title = new Label();
                title.Text = "Cofoty5 Renamer";
                title.Font = new Font("Malgun Gothic", 11f, FontStyle.Bold);
                title.SetBounds(14, 12, 252, 24);
                var ver = new Label();
                ver.Text = "버전 " + Version;
                ver.SetBounds(14, 38, 252, 16);
                var by = new Label();
                by.Text = "제작: 완성형5번유형 ↗";
                by.Font = new Font("Malgun Gothic", 8f, FontStyle.Underline);
                by.Cursor = Cursors.Hand;
                by.SetBounds(14, 56, 180, 16);
                by.Click += delegate
                {
                    try { Process.Start(LinkUrl); } catch { }
                };

                var ok = new Btn("확인", "pri");
                ok.SetBounds(200, 156, 66, 24);
                ok.DialogResult = DialogResult.OK;

                var chk = new CheckBox();
                chk.Text = "창 크기·위치·접은 메뉴 기억";
                chk.AutoSize = false;
                chk.Checked = rememberWin;
                chk.SetBounds(14, 122, 252, 20);
                chk.CheckedChanged += delegate { rememberWin = chk.Checked; SaveSettings(); };

                Action recolor = null;
                var themes = new[] { Theme.Light, Theme.Mid, Theme.Dark };
                var names = new[] { "밝게", "중간", "어둡게" };
                var tbs = new List<Btn>();
                for (int i = 0; i < 3; i++)
                {
                    var th = themes[i];
                    var bt = new Btn(names[i], "sec");
                    bt.SetBounds(14 + i * 86, 86, 80, 26);
                    bt.Click += delegate { ApplyTheme(th); SaveSettings(); recolor(); };
                    tbs.Add(bt);
                    f.Controls.Add(bt);
                }
                recolor = delegate
                {
                    f.BackColor = T.Bg;
                    title.ForeColor = T.Text;
                    ver.ForeColor = T.Muted;
                    by.ForeColor = T.Accent;
                    chk.BackColor = T.Bg;
                    chk.ForeColor = T.Text;
                    for (int j = 0; j < tbs.Count; j++) { tbs[j].On = themes[j] == T; tbs[j].Restyle(T); }
                    ok.Restyle(T);
                };
                f.Controls.AddRange(new Control[] { title, ver, by, chk, ok });
                f.AcceptButton = ok;
                f.CancelButton = ok;
                recolor();
                f.ShowDialog(this);
            }
        }

        // ---------------- 정렬 / 썸네일 ----------------
        void BuildMenus()
        {
            sortMenu = new ContextMenuStrip();
            string[] labs = { "이름순", "이름 역순", "생성일순", "생성일 역순" };
            foreach (bool nw in new[] { false, true })
            {
                var top = new ToolStripMenuItem(nw ? "New Name 기준" : "Old Name 기준");
                for (int i = 0; i < 4; i++)
                {
                    bool byNew = nw, date = i >= 2, desc = i % 2 == 1;
                    var mi = new ToolStripMenuItem(labs[i]);
                    mi.Click += delegate { SortBy(byNew, date, desc); };
                    top.DropDownItems.Add(mi);
                }
                sortMenu.Items.Add(top);
            }

            thumbMenu = new ContextMenuStrip();
            string[] tl = { "썸네일 없음", "작게", "보통", "크게" };
            for (int i = 0; i < 4; i++)
            {
                int px = ThumbSizes[i];
                var mi = new ToolStripMenuItem(tl[i]);
                mi.Click += delegate { SetThumb(px); };
                thumbMenu.Items.Add(mi);
            }
            thumbMenu.Opening += delegate
            {
                for (int i = 0; i < 4; i++) ((ToolStripMenuItem)thumbMenu.Items[i]).Checked = ThumbSizes[i] == thumbPx;
            };
        }

        void SortBy(bool byNew, bool byDate, bool desc)
        {
            if (items.Count < 2) return;
            var before = Snap();
            List<Item> sorted;
            if (byDate)
            {
                var cr = new Dictionary<Item, DateTime>();
                foreach (var it in items)
                {
                    DateTime d;
                    try { d = File.GetCreationTime(it.Src); } catch { d = DateTime.MinValue; }
                    cr[it] = d;
                }
                sorted = (desc ? items.OrderByDescending(it => cr[it]) : items.OrderBy(it => cr[it])).ToList();
            }
            else
            {
                int sign = desc ? -1 : 1;
                sorted = items.OrderBy(it => it, Comparer<Item>.Create(
                    (x, y) => sign * Ops.NatCmp(byNew ? x.NewName : x.Name, byNew ? y.NewName : y.Name))).ToList();
            }
            items.Clear();
            items.AddRange(sorted);
            Record(before);
            Refresh(new List<int>());
            Status((byNew ? "New Name" : "Old Name") + " 기준 " + (byDate ? "생성일" : "이름") + (desc ? " 역순" : "순") + " 정렬");
        }

        void SetThumb(int px)
        {
            thumbPx = px;
            ClearThumbCache();
            var old = lv.SmallImageList;
            lv.SmallImageList = new ImageList { ImageSize = new Size(1, px > 0 ? Math.Min(256, px + 4) : 20) };
            if (old != null) old.Dispose();
            FitColumns();
            Refresh(null);
            Status(px > 0 ? "썸네일 표시 (" + px + "px)" : "썸네일 끔");
        }

        void ClearThumbCache()
        {
            foreach (var b in thumbCache.Values) if (b != null) b.Dispose();
            thumbCache.Clear();
            thumbLoading.Clear();
        }

        static readonly string[] ImgExt = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".tif", ".tiff" };

        Bitmap GetThumb(Item it)
        {
            string path = it.Src;
            int px = thumbPx;
            string key = path + "|" + px;
            Bitmap cached;
            if (thumbCache.TryGetValue(key, out cached)) return cached;
            if (thumbLoading.Contains(key)) return null;
            if (Array.IndexOf(ImgExt, Path.GetExtension(path).ToLowerInvariant()) < 0)
            {
                thumbCache[key] = null;
                return null;
            }
            if (thumbCache.Count > Math.Max(20, Math.Min(600, 16000000 / (px * px)))) ClearThumbCache();
            thumbLoading.Add(key);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                Bitmap res = null;
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var img = Image.FromStream(fs, false, false))
                    {
                        double sc = Math.Min((double)px / img.Width, (double)px / img.Height);
                        if (sc > 1) sc = 1;
                        int w = Math.Max(1, (int)(img.Width * sc)), h = Math.Max(1, (int)(img.Height * sc));
                        res = new Bitmap(w, h);
                        using (var g = Graphics.FromImage(res))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                            g.DrawImage(img, 0, 0, w, h);
                        }
                    }
                }
                catch { res = null; }
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        thumbLoading.Remove(key);
                        if (px == thumbPx) { thumbCache[key] = res; lv.Invalidate(); }
                        else if (res != null) res.Dispose();
                    }));
                }
                catch { if (res != null) res.Dispose(); }
            });
            return null;
        }

        // ---------------- 중복 이름 ----------------
        static string Key(string dir, string name) { return (dir ?? "") + "\\" + name; }

        List<List<int>> FindDup()
        {
            var map = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < items.Count; i++)
            {
                string k = Key(items[i].NewDir, items[i].NewName);
                List<int> l;
                if (!map.TryGetValue(k, out l)) { l = new List<int>(); map[k] = l; }
                l.Add(i);
            }
            return map.Values.Where(l => l.Count > 1).ToList();
        }

        // 같은 이름이 된 파일들 중 (바뀌지 않은 파일 → 목록 위쪽 순) 첫 번째만 이름을 유지하고, 나머지는 '-'를 붙인다.
        int ResolveDup(List<List<int>> groups)
        {
            var used = new HashSet<string>(items.Select(i => Key(i.NewDir, i.NewName)), StringComparer.OrdinalIgnoreCase);
            var sources = new HashSet<string>(items.Select(i => Key(i.Dir, i.Name)), StringComparer.OrdinalIgnoreCase);
            int n = 0;
            foreach (var g in groups)
            {
                var order = g.OrderBy(i => items[i].Changed ? 1 : 0).ThenBy(i => i).ToList();
                for (int j = 1; j < order.Count; j++)
                {
                    var it = items[order[j]];
                    string stem, ext;
                    Ops.Split(it.NewName, out stem, out ext);
                    int k = 1;
                    string cand;
                    while (true)
                    {
                        cand = stem + new string('-', k) + ext;
                        string key = Key(it.NewDir, cand);
                        if (!used.Contains(key) && (!File.Exists(key) || sources.Contains(key))) break;
                        k++;
                    }
                    used.Add(Key(it.NewDir, cand));
                    it.NewName = cand;
                    n++;
                }
            }
            return n;
        }

        // ---------------- 상태 / 기록 ----------------
        void Status(string s) { status.Text = s; }

        List<St> Snap() { return items.Select(it => new St(it)).ToList(); }

        static bool SameState(List<St> a, List<St> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (!ReferenceEquals(a[i].It, b[i].It) || a[i].N != b[i].N || a[i].D != b[i].D) return false;
            return true;
        }

        void Record(List<St> before)
        {
            if (SameState(before, Snap())) return;
            dupHi.Clear();
            undo.Add(before);
            if (undo.Count > 100) undo.RemoveAt(0);
            redo.Clear();
        }

        void Restore(List<St> state)
        {
            dupHi.Clear();
            items.Clear();
            foreach (var s in state)
            {
                s.It.NewName = s.N;
                s.It.NewDir = s.D;
                items.Add(s.It);
            }
        }

        void Undo()
        {
            if (undo.Count == 0) { Status("더 이상 되돌릴 작업이 없습니다."); return; }
            redo.Add(Snap());
            var st = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            Restore(st);
            Refresh(new List<int>());
            Status("되돌렸습니다. (Ctrl+Z)");
        }

        void Redo()
        {
            if (redo.Count == 0) { Status("다시 실행할 작업이 없습니다."); return; }
            undo.Add(Snap());
            var st = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            Restore(st);
            Refresh(new List<int>());
            Status("다시 실행했습니다. (Ctrl+Y)");
        }

        // ---------------- 목록 갱신 / 선택 ----------------
        void Refresh(List<int> keep)
        {
            var sel = keep ?? lv.SelectedIndices.Cast<int>().ToList();
            inRefresh = true;
            lv.BeginUpdate();
            lv.Items.Clear();
            foreach (var it in items)
                lv.Items.Add(new ListViewItem(new[] { it.Name, it.NewName }));
            foreach (int i in sel)
                if (i >= 0 && i < lv.Items.Count) lv.Items[i].Selected = true;
            lv.EndUpdate();
            inRefresh = false;
            FitColumns();
            PlaceEmpty();
            if (items.Count == 0 && allMode) SetAll(false);
        }

        List<int> Targets()
        {
            var sel = lv.SelectedIndices.Cast<int>().OrderBy(i => i).ToList();
            if (sel.Count > 0) return sel;
            return Enumerable.Range(0, items.Count).ToList();
        }

        void SetAll(bool on)
        {
            allMode = on;
            selAll.On = on;
            selAll.Restyle(T);
        }

        void SelectAllToggle()
        {
            if (allMode) { SetAll(false); return; }
            ClearSelection();
            SetAll(true);
            Status("모두 선택: 전체 파일이 대상입니다.");
        }

        void ClearSelection()
        {
            inRefresh = true;
            foreach (ListViewItem it in lv.SelectedItems) it.Selected = false;
            inRefresh = false;
        }

        // ---------------- 작업 실행 ----------------
        void RunOp(Func<string, int, string> fn, string label)
        {
            if (items.Count == 0) { Status("목록이 비어 있습니다."); return; }
            var before = Snap();
            int ok = 0, skip = 0, k = 0;
            foreach (int idx in Targets())
            {
                var it = items[idx];
                string r = fn(it.NewName, k);
                k++;
                if (r == null) skip++;
                else { it.NewName = r; ok++; }
            }
            Record(before);
            Refresh(null);
            Status(label + ": " + ok + "개 적용, " + skip + "개 건너뜀");
        }

        string[] Ask(string title, string[] labels, string[] defaults, string[][] options)
        {
            return Prompt.Ask(this, T, title, labels, defaults, options);
        }

        int AskCount(string title)
        {
            var r = Ask(title, new[] { "지울 글자 수" }, new[] { lastCount.ToString() }, new[] { new[] { "#1,999" } });
            if (r == null) return 0;
            int n;
            if (!int.TryParse(r[0].Trim(), out n) || n <= 0) { Status("1 이상의 숫자를 입력하세요."); return 0; }
            lastCount = n;
            return n;
        }

        void FStripFront()
        {
            int n = AskCount("앞부터 지우기");
            if (n > 0) RunOp((nm, k) => Ops.StripFront(nm, n), "앞 " + n + "글자 삭제");
        }

        void FStripBack()
        {
            int n = AskCount("뒤부터 지우기");
            if (n > 0) RunOp((nm, k) => Ops.StripBack(nm, n), "뒤 " + n + "글자 삭제");
        }

        void FReplace()
        {
            var r = Ask("문자열 바꾸기", new[] { "찾을 문자열", "바꿀 문자열" }, new[] { "", "" }, null);
            if (r != null) RunOp((n, k) => Ops.Replace(n, r[0], r[1]), "문자열 바꾸기");
        }

        void FPrefix()
        {
            var r = Ask("앞이름 붙이기", new[] { "붙일 문자열" }, new[] { "" }, null);
            if (r != null) RunOp((n, k) => Ops.Prefix(n, r[0]), "앞이름 붙이기");
        }

        void FSuffix()
        {
            var r = Ask("뒷이름 붙이기", new[] { "붙일 문자열" }, new[] { "" }, null);
            if (r != null) RunOp((n, k) => Ops.Suffix(n, r[0]), "뒷이름 붙이기");
        }

        void FPad()
        {
            var r = Ask("자리수 맞추기", new[] { "자리수" }, new[] { "3" }, new[] { new[] { "#1,20" } });
            int w;
            if (r != null && int.TryParse(r[0].Trim(), out w) && w > 0)
                RunOp((n, k) => Ops.PadDigits(n, w), "자리수 맞추기");
        }

        void FNumber()
        {
            var r = Ask("번호 붙이기", new[] { "시작 번호", "자리수", "위치" }, new[] { "1", "3", "앞" },
                new[] { new[] { "#0,999999" }, new[] { "#1,20" }, new[] { "앞", "뒤" } });
            if (r == null) return;
            int start, width;
            if (!int.TryParse(r[0].Trim(), out start)) start = 1;
            if (!int.TryParse(r[1].Trim(), out width)) width = 1;
            bool front = r[2] == "앞";
            RunOp((n, k) => Ops.Number(n, start + k, width, front), "번호 붙이기");
        }

        void FAddExt()
        {
            var r = Ask("확장자 추가", new[] { "확장자" }, new[] { "" }, null);
            if (r != null) RunOp((n, k) => Ops.AddExt(n, r[0]), "확장자 추가");
        }

        void FChangeExt()
        {
            var r = Ask("확장자 변경", new[] { "새 확장자" }, new[] { "" }, null);
            if (r != null && r[0].Trim().Length > 0) RunOp((n, k) => Ops.ChangeExt(n, r[0]), "확장자 변경");
        }

        // ---------------- 파일 추가 ----------------
        void HookDrop(Control c)
        {
            c.AllowDrop = true;
            c.DragEnter += delegate (object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            c.DragDrop += delegate (object s, DragEventArgs e)
            {
                var f = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (f != null) AddPaths(f);
            };
        }

        void AddPaths(IEnumerable<string> paths)
        {
            var before = Snap();
            var existing = new HashSet<string>(items.Select(i => i.Src), StringComparer.OrdinalIgnoreCase);
            var list = new List<string>();
            foreach (var p in paths)
            {
                if (Directory.Exists(p))
                {
                    try { list.AddRange(Directory.GetFiles(p)); } catch { }
                }
                else if (File.Exists(p)) list.Add(p);
            }
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var uniq = new List<string>();
            foreach (var p in list) if (seen.Add(p)) uniq.Add(p);
            uniq.Sort((a, b) => Ops.NatCmp(Path.GetFileName(a), Path.GetFileName(b)));
            foreach (var p in uniq)
            {
                string full = Path.GetFullPath(p);
                if (existing.Add(full)) items.Add(new Item(full));
            }
            Record(before);
            Refresh(null);
            Status(items.Count + "개 파일");
        }

        void AddFiles()
        {
            using (var d = new OpenFileDialog())
            {
                d.Title = "파일 추가";
                d.Multiselect = true;
                if (d.ShowDialog(this) == DialogResult.OK) AddPaths(d.FileNames);
            }
        }

        void AddFolder()
        {
            using (var d = new FolderBrowserDialog())
            {
                d.Description = "폴더 추가";
                if (d.ShowDialog(this) == DialogResult.OK) AddPaths(new[] { d.SelectedPath });
            }
        }

        // ---------------- 실제 변경 / 되돌리기 / 비우기 ----------------
        void RealRename()
        {
            if (items.Count == 0) return;
            bool confirmed = false;
            var dups = FindDup();
            if (dups.Count > 0)
            {
                int files = dups.Sum(g => g.Count);
                string msg = "변경 후 같은 이름이 되는 파일이 있습니다. (" + dups.Count + "개 이름, 파일 " + files + "개)"
                    + Environment.NewLine + Environment.NewLine
                    + "진행하면 목록에서 위쪽 파일이 이름을 유지하고, 나머지는 이름 뒤(확장자 앞)에 - 가 하나씩 더 붙습니다."
                    + Environment.NewLine + "예) 1, 1, 1  →  1, 1-, 1--";
                if (!ConfirmDlg.Ask(this, T, "중복되는 이름", msg, "진행"))
                {
                    foreach (var g in dups) foreach (int i in g) dupHi.Add(items[i]);
                    lv.Invalidate();
                    lv.EnsureVisible(dups.SelectMany(g => g).Min());
                    Status("중복되는 이름이 " + files + "개 표시되었습니다.");
                    return;
                }
                var before = Snap();
                ResolveDup(dups);
                Record(before);
                Refresh(null);
                confirmed = true;
            }
            var problems = Renamer.Check(items);
            if (problems.Count > 0)
            {
                MessageBox.Show(this, "변경할 수 없습니다.\n\n" + string.Join("\n", problems.Take(12).ToArray())
                    + (problems.Count > 12 ? "\n..." : ""), "실제 파일 변경", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            int cnt = items.Count(it => it.Changed);
            if (cnt == 0) { Status("바뀐 이름이 없습니다."); return; }
            if (!confirmed && MessageBox.Show(this, cnt + "개 파일의 이름을 실제로 변경합니다.\n계속할까요?", "실제 파일 변경",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            int n;
            string err = Renamer.Apply(items, out n);
            if (err != null)
            {
                Refresh(null);
                MessageBox.Show(this, "오류로 중단하고 되돌렸습니다.\n\n" + err, "실제 파일 변경", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            undo.Clear();
            redo.Clear();
            ClearThumbCache();
            if (chkAuto.Checked) items.Clear();
            Refresh(null);
            Status(n + "개 파일 이름을 변경했습니다.");
        }

        void RevertAll()
        {
            if (items.Count == 0) return;
            if (!items.Any(it => it.Changed)) { Status("되돌릴 변경이 없습니다."); return; }
            if (MessageBox.Show(this, "목록의 모든 파일을 원래 이름으로 되돌립니다.\n계속할까요?", "모두 되돌리기",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            var before = Snap();
            foreach (var it in items) { it.NewName = it.Name; it.NewDir = it.Dir; }
            Record(before);
            Refresh(null);
            Status("모두 원래 이름으로 되돌렸습니다.");
        }

        void ClearList()
        {
            var before = Snap();
            items.Clear();
            Record(before);
            Refresh(null);
            Status("목록을 비웠습니다.");
        }

        void EditSelected()
        {
            if (reorderOn || lv.SelectedIndices.Count != 1) return;
            var it = items[lv.SelectedIndices[0]];
            var r = Ask("직접 바꾸기", new[] { "새 이름" }, new[] { it.NewName }, null);
            if (r != null && r[0].Trim().Length > 0)
            {
                var before = Snap();
                it.NewName = r[0].Trim();
                Record(before);
                Refresh(null);
            }
        }

        void DeleteSelected()
        {
            var sel = lv.SelectedIndices.Cast<int>().OrderByDescending(i => i).ToList();
            if (sel.Count == 0) return;
            var before = Snap();
            foreach (int i in sel) items.RemoveAt(i);
            Record(before);
            Refresh(new List<int>());
        }

        // ---------------- 순서 변경 ----------------
        void MoveSel(int delta)
        {
            var sel = lv.SelectedIndices.Cast<int>().OrderBy(i => i).ToList();
            if (sel.Count == 0) return;
            var before = Snap();
            var moved = new List<int>();
            var order = delta < 0 ? sel : Enumerable.Reverse(sel).ToList();
            foreach (int i in order)
            {
                int j = i + delta;
                if (j >= 0 && j < items.Count && !sel.Contains(j))
                {
                    var tmp = items[i]; items[i] = items[j]; items[j] = tmp;
                    moved.Add(j);
                }
                else moved.Add(i);
            }
            Record(before);
            Refresh(moved);
            lv.Focus();
        }

        void ToggleReorder()
        {
            reorderOn = !reorderOn;
            reorderBtn.On = reorderOn;
            reorderBtn.Restyle(T);
            reorderBtn.Text = reorderOn ? "직접순서 ON" : "직접순서변경";
            lv.Cursor = reorderOn ? Cursors.SizeAll : Cursors.Default;
            Status(reorderOn ? "목록의 파일을 끌어서 순서를 바꾸세요." : "직접순서변경 해제");
        }

        void OnListMouseDown(object sender, MouseEventArgs e)
        {
            if (!reorderOn || e.Button != MouseButtons.Left) return;
            var hit = lv.HitTest(e.Location).Item;
            if (hit == null) { dragIds = null; return; }
            int hi = hit.Index;
            var sel = lv.SelectedIndices.Cast<int>().OrderBy(i => i).ToList();
            dragIds = sel.Contains(hi) ? sel.ToArray() : new[] { hi };
            dragBefore = Snap();
        }

        void OnListMouseMove(object sender, MouseEventArgs e)
        {
            if (!reorderOn || dragIds == null || e.Button != MouseButtons.Left) return;
            var t = lv.HitTest(e.Location).Item;
            if (t == null) return;
            int ti = t.Index;
            if (dragIds.Contains(ti)) return;
            var ids = dragIds;
            var target = items[ti];
            var moving = ids.Select(i => items[i]).ToList();
            var rest = new List<Item>();
            for (int i = 0; i < items.Count; i++) if (!ids.Contains(i)) rest.Add(items[i]);
            int tpos = rest.IndexOf(target);
            int pos = ti < ids[0] ? tpos : tpos + 1;
            rest.InsertRange(pos, moving);
            items.Clear();
            items.AddRange(rest);
            dragIds = Enumerable.Range(pos, moving.Count).ToArray();
            Refresh(dragIds.ToList());
        }

        void OnListMouseUp(object sender, MouseEventArgs e)
        {
            if (dragBefore != null)
            {
                Record(dragBefore);
                dragBefore = null;
            }
            dragIds = null;
        }

        // ---------------- 키보드 ----------------
        void OnListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.A)
            {
                ClearSelection();
                SetAll(true);
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (e.Control || e.Alt || e.Shift) return;
            int d = 0;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Left || e.KeyCode == Keys.Oemcomma) d = -1;
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Right || e.KeyCode == Keys.OemPeriod) d = 1;
            if (d != 0)
            {
                MoveSel(d);
                e.Handled = e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Delete)
            {
                DeleteSelected();
                e.Handled = e.SuppressKeyPress = true;
            }
        }

        void OnFormKeyDown(object sender, KeyEventArgs e)
        {
            if (!e.Control) return;
            if (e.KeyCode == Keys.S) { RealRename(); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Z && !e.Shift) { Undo(); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Y || (e.KeyCode == Keys.Z && e.Shift)) { Redo(); e.Handled = e.SuppressKeyPress = true; }
        }
    }
}
