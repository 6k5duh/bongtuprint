using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Bongtu
{
    internal static class App
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var icon = new Icon(typeof(App), "BongtuPrint.ico"))
            using (var window = new MainWindow { Icon = icon })
                Application.Run(window);
        }
    }

    internal sealed class MainWindow : Form
    {
        readonly TextBox department = new TextBox(), name = new TextBox(), custom = new TextBox();
        readonly ComboBox occasions = new ComboBox();
        readonly RadioButton front = new RadioButton(), back = new RadioButton();
        readonly TableLayoutPanel senderFields = InputPanel(), frontFields = InputPanel();
        readonly Label customLabel = LabelText("직접 입력 문구", 10, false);
        readonly RadioButton company = new RadioButton(), union = new RadioButton();
        readonly ComboBox printers = new ComboBox();
        readonly Label previewLabel = new Label(), status = new Label();
        readonly Preview preview = new Preview();
        readonly Button submit = new Button(), adjust = new Button();
        readonly Preferences settings = Preferences.Load(Preferences.Location);
        readonly TableLayoutPanel editor = Stack(8);
        bool initializing = true, busy;
        Envelope Paper { get { return union.Checked ? Envelope.Union : Envelope.Company; } }
        string Printer { get { return printers.SelectedItem as string ?? ""; } }

        string SideName { get { return front.Checked ? "전면" : "후면"; } }
        string FeedHint { get { return "덮개를 펼치고 봉투 " + SideName + "이 인쇄되도록 급지해 주세요."; } }

        public MainWindow()
        {
            Text = "경조사 봉투 인쇄";
            Font = Theme.Font(10);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            BackColor = Color.White;
            ForeColor = Theme.Ink;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(902, 680);
            MinimumSize = new Size(810, 640);
            var shell = Stack(3);
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 69));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            Controls.Add(shell);
            var heading = LabelText("경조사 봉투 인쇄", 21, true);
            heading.BackColor = Theme.Ink;
            heading.ForeColor = Color.White;
            heading.Padding = new Padding(25, 0, 0, 1);
            shell.Controls.Add(heading, 0, 0);

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.Controls.Add(body, 0, 1);
            editor.Padding = new Padding(25, 12, 25, 18);
            body.Controls.Add(editor, 0, 0);
            foreach (int height in new[] { 160, 40, 68, 42, 35, 32 })
                editor.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            var inputs = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            inputs.Controls.Add(senderFields);
            inputs.Controls.Add(frontFields);
            frontFields.Visible = false;
            editor.Controls.Add(inputs, 0, 0);
            senderFields.Controls.Add(LabelText("보내는 분", 15, true), 0, 0);
            AddInput(senderFields, LabelText("소속 부서 (선택)", 10, false), department, 1);
            AddInput(senderFields, LabelText("이름", 10, false), name, 3);
            department.MaxLength = 28;
            name.MaxLength = 20;
            frontFields.Controls.Add(LabelText("전면 문구", 15, true), 0, 0);
            frontFields.Controls.Add(LabelText("경조사 선택", 10, false), 0, 1);
            occasions.AccessibleName = "경조사 선택";
            occasions.Dock = DockStyle.Top;
            occasions.DropDownStyle = ComboBoxStyle.DropDownList;
            occasions.Margin = new Padding(0, 1, 0, 0);
            occasions.Items.AddRange(Occasion.Options);
            frontFields.Controls.Add(occasions, 0, 2);
            AddInput(frontFields, customLabel, custom, 3);
            occasions.SelectedIndexChanged += delegate
            {
                bool direct = occasions.SelectedItem == Occasion.Custom;
                customLabel.Visible = custom.Visible = direct;
                UpdatePreview(null);
                if (direct && front.Checked && !initializing) custom.Focus();
            };
            occasions.SelectedIndex = 0;

            editor.Controls.Add(LabelText("봉투 규격", 13, true), 0, 1);
            var options = Stack(2);
            foreach (var item in new[] { company, union })
            {
                Envelope p = item == company ? Envelope.Company : Envelope.Union;
                options.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
                item.Text = p.Name + "     " + p.SizeText;
                item.Dock = DockStyle.Fill;
                item.Margin = new Padding(0);
                options.Controls.Add(item, 0, item == company ? 0 : 1);
                item.CheckedChanged += delegate { if (item.Checked) ChangedSelection(); };
            }
            editor.Controls.Add(options, 0, 2);
            editor.Controls.Add(LabelText("프린터", 13, true), 0, 3);
            var picker = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            picker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            picker.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
            printers.Dock = DockStyle.Fill;
            printers.AccessibleName = "프린터 선택";
            printers.DropDownStyle = ComboBoxStyle.DropDownList;
            printers.Margin = new Padding(0, 2, 6, 0);
            printers.SelectedIndexChanged += delegate { ChangedSelection(); };
            picker.Controls.Add(printers, 0, 0);
            var refresh = new Button { Text = "새로 고침", Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 3) };
            refresh.Click += delegate { ReloadPrinters(); };
            picker.Controls.Add(refresh, 1, 0);
            editor.Controls.Add(picker, 0, 4);
            adjust.Text = "인쇄 위치·방향 보정";
            adjust.AutoSize = true;
            adjust.Anchor = AnchorStyles.Left;
            adjust.FlatStyle = FlatStyle.Flat;
            adjust.FlatAppearance.BorderSize = 0;
            adjust.ForeColor = Theme.Green;
            adjust.Margin = Padding.Empty;
            adjust.Click += delegate { Calibrate(); };
            editor.Controls.Add(adjust, 0, 5);
            submit.Text = "봉투 1장 인쇄";
            submit.Dock = DockStyle.Fill;
            submit.Margin = Padding.Empty;
            submit.Font = Theme.Font(12, true);
            submit.BackColor = Theme.Green;
            submit.ForeColor = Color.White;
            submit.FlatStyle = FlatStyle.Flat;
            submit.FlatAppearance.BorderSize = 0;
            submit.Click += async delegate { await Submit(); };
            editor.Controls.Add(submit, 0, 7);

            var proof = Stack(3);
            proof.Padding = new Padding(18, 12, 18, 10);
            proof.BackColor = Theme.Canvas;
            proof.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            proof.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            proof.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            var proofHeader = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3,
                RowCount = 1, Margin = Padding.Empty };
            proofHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            proofHeader.Controls.Add(LabelText("봉투 미리보기", 13, true), 0, 0);
            foreach (var side in new[] { front, back })
            {
                proofHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
                side.Text = side == front ? "전면" : "후면";
                side.AccessibleName = side.Text;
                side.TextAlign = ContentAlignment.MiddleLeft;
                side.Dock = DockStyle.Fill;
                side.Margin = new Padding(0, 4, 0, 4);
                side.ForeColor = Theme.Ink;
                proofHeader.Controls.Add(side, side == front ? 1 : 2, 0);
            }
            back.Checked = true;
            front.CheckedChanged += delegate { ChangeSide(); };
            proof.Controls.Add(proofHeader, 0, 0);
            proof.Controls.Add(preview, 0, 1);
            previewLabel.Dock = DockStyle.Fill;
            previewLabel.ForeColor = Theme.Muted;
            previewLabel.TextAlign = ContentAlignment.MiddleCenter;
            proof.Controls.Add(previewLabel, 0, 2);
            body.Controls.Add(proof, 1, 0);
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Padding = new Padding(22, 0, 8, 0);
            status.BackColor = Color.FromArgb(245, 247, 243);
            status.ForeColor = Theme.Muted;
            status.Margin = Padding.Empty;
            shell.Controls.Add(status, 0, 2);
            company.Checked = settings.LastEnvelope != Envelope.Union.Name;
            union.Checked = !company.Checked;
            ReloadPrinters();
            initializing = false;
            ChangeSide();
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (busy) e.Cancel = true; };
            Shown += delegate { department.Focus(); };
        }

        internal static TableLayoutPanel Stack(int rows)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows, Margin = Padding.Empty };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return t;
        }

        internal static Label LabelText(string text, float size, bool bold)
        {
            return new Label { Text = text, Dock = DockStyle.Fill, Margin = Padding.Empty,
                Font = Theme.Font(size, bold), TextAlign = ContentAlignment.MiddleLeft };
        }

        static TableLayoutPanel InputPanel()
        {
            var panel = Stack(5);
            foreach (int height in new[] { 36, 25, 36, 25, 38 })
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            return panel;
        }

        void AddInput(TableLayoutPanel panel, Label label, TextBox field, int row)
        {
            panel.Controls.Add(label, 0, row);
            field.Dock = DockStyle.Top;
            field.Margin = new Padding(0, 1, 0, 0);
            field.Font = Theme.Font(12);
            field.AccessibleName = label.Text;
            field.TextChanged += delegate { UpdatePreview(null); };
            panel.Controls.Add(field, 0, row + 1);
        }

        void ChangeSide()
        {
            senderFields.Visible = !front.Checked;
            frontFields.Visible = front.Checked;
            if (Printer.Length > 0) status.Text = FeedHint;
            UpdatePreview(null);
        }

        void ReloadPrinters()
        {
            bool previous = initializing;
            initializing = true;
            string wanted = Printer.Length > 0 ? Printer : settings.LastPrinter;
            printers.Items.Clear();
            try
            {
                string[] list = PrinterSettings.InstalledPrinters.Cast<string>().OrderBy(p => p).ToArray();
                printers.Items.AddRange(list);
                string defaultName = new PrinterSettings().PrinterName;
                string chosen = list.FirstOrDefault(p => p == wanted)
                    ?? list.FirstOrDefault(p => p.IndexOf("P1566", StringComparison.OrdinalIgnoreCase) >= 0)
                    ?? list.FirstOrDefault(p => p.IndexOf("P1560", StringComparison.OrdinalIgnoreCase) >= 0)
                    ?? list.FirstOrDefault(p => p == defaultName) ?? list.FirstOrDefault();
                if (chosen != null) printers.SelectedItem = chosen;
                status.Text = chosen == null ? "Windows에서 프린터를 추가한 후 새로 고침을 누르세요." : FeedHint;
            }
            catch (Exception e) { status.Text = "프린터 목록을 읽을 수 없습니다. " + e.Message; }
            initializing = previous;
            UpdatePreview(null);
        }

        void ChangedSelection()
        {
            if (initializing) return;
            settings.LastPrinter = Printer;
            settings.LastEnvelope = Paper.Name;
            UpdatePreview(null);
            SaveSettings();
        }

        void SaveSettings()
        {
            try { settings.Save(Preferences.Location); }
            catch (Exception e) { MessageBox.Show(this, "설정을 저장하지 못했습니다.\n" + e.Message, Text); }
        }

        void UpdatePreview(Adjustment temporary)
        {
            if (initializing) return;
            var a = temporary ?? settings.For(Printer, Paper.Name);
            bool sample = !front.Checked && string.IsNullOrWhiteSpace(name.Text) && string.IsNullOrWhiteSpace(department.Text);
            string hint = null;
            bool hasInput;
            if (front.Checked)
            {
                var choice = (Occasion)occasions.SelectedItem;
                string phrase = (choice == Occasion.Custom ? custom.Text : choice.Text).Trim().Normalize();
                int limit = Inscription.FrontMaxLength(Paper);
                bool tooLong = StringInfo.ParseCombiningCharacters(phrase).Length > limit;
                hasInput = phrase.Length > 0 && !tooLong;
                preview.Page = Inscription.Front(Paper, a, tooLong ? "" : phrase);
                if (tooLong) hint = "한 줄에 " + limit + "자까지 입력할 수 있습니다.";
                else if (!hasInput) hint = "전면에 인쇄할 문구를 입력해 주세요.";
            }
            else
            {
                hasInput = !string.IsNullOrWhiteSpace(name.Text);
                preview.Page = new Inscription(Paper, a, sample ? "총무부" : department.Text,
                    sample ? "홍길동" : name.Text);
            }
            bool fits = preview.Page.FitsEnvelope();
            if (!fits) hint = "글자가 봉투 밖에 있습니다. 인쇄 위치를 보정해 주세요.";
            preview.Sample = sample;
            previewLabel.Text = hint ?? ((sample ? "입력 예시" : Paper.Name) + "  ·  " + SideName +
                (a.Reverse ? "  ·  180° 회전" : ""));
            preview.Invalidate();
            submit.Enabled = !busy && Printer.Length > 0 && hasInput && fits;
            adjust.Enabled = !busy && Printer.Length > 0;
        }

        void Calibrate()
        {
            using (var dialog = new Calibration(settings.For(Printer, Paper.Name), UpdatePreview))
            {
                dialog.Icon = Icon;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    settings.Put(dialog.Value);
                    SaveSettings();
                }
            }
            UpdatePreview(null);
        }

        async Task Submit()
        {
            if (!submit.Enabled || busy) return;
            string printer = Printer;
            var sheet = preview.Page;
            busy = true;
            editor.Enabled = front.Enabled = back.Enabled = false;
            status.Text = "봉투 " + SideName + " 1장을 프린터에 보내고 있습니다…";
            try
            {
                await Task.Run(() => WindowsPrint.Print(printer, sheet));
                status.Text = printer + " 인쇄 대기열에 봉투 " + SideName + " 1장을 보냈습니다.";
                settings.LastPrinter = printer;
                settings.LastEnvelope = Paper.Name;
                SaveSettings();
            }
            catch (Exception e)
            {
                status.Text = "인쇄가 중단되었습니다.";
                MessageBox.Show(this, e.Message, "봉투 인쇄", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            finally { busy = false; editor.Enabled = front.Enabled = back.Enabled = true; UpdatePreview(null); }
        }
    }
}
