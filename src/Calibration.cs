using System;
using System.Drawing;
using System.Windows.Forms;

namespace Bongtu
{
    internal sealed class Calibration : Form
    {
        readonly NumericUpDown right = Distance(), down = Distance();
        readonly ComboBox feed = new ComboBox();
        readonly CheckBox reverse = new CheckBox();
        readonly Adjustment original;

        public Adjustment Value
        {
            get { return new Adjustment { Printer = original.Printer, EnvelopeName = original.EnvelopeName,
                Right = right.Value, Down = down.Value, Reverse = reverse.Checked, Feed = (FeedAlignment)feed.SelectedIndex }; }
        }

        static NumericUpDown Distance()
        {
            return new NumericUpDown { Minimum = -25, Maximum = 25, DecimalPlaces = 1,
                Increment = 0.5m, Dock = DockStyle.Top, TextAlign = HorizontalAlignment.Right };
        }

        public Calibration(Adjustment current, Action<Adjustment> preview)
        {
            original = current;
            Text = "인쇄 위치·방향 보정";
            Font = Theme.Font(10);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            BackColor = Color.White;
            ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = false;
            ClientSize = new Size(430, 352);
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2, RowCount = 8 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            foreach (int height in new[] { 33, 30, 39, 39, 39, 40, 43 })
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(grid);
            var title = MainWindow.LabelText(current.EnvelopeName + " 위치 보정", 14, true);
            grid.Controls.Add(title, 0, 0); grid.SetColumnSpan(title, 2);
            var printer = MainWindow.LabelText(current.Printer, 9, false);
            printer.AutoEllipsis = true;
            grid.Controls.Add(printer, 0, 1); grid.SetColumnSpan(printer, 2);
            grid.Controls.Add(MainWindow.LabelText("가로 이동  (오른쪽 + mm)", 10, false), 0, 2);
            grid.Controls.Add(MainWindow.LabelText("세로 이동  (아래쪽 + mm)", 10, false), 0, 3);
            right.Value = Math.Max(right.Minimum, Math.Min(right.Maximum, current.Right));
            down.Value = Math.Max(down.Minimum, Math.Min(down.Maximum, current.Down));
            right.AccessibleName = "가로 이동 밀리미터";
            down.AccessibleName = "세로 이동 밀리미터";
            grid.Controls.Add(right, 1, 2); grid.Controls.Add(down, 1, 3);
            grid.Controls.Add(MainWindow.LabelText("급지함에서 봉투 위치", 10, false), 0, 4);
            feed.AccessibleName = "급지함에서 봉투 위치";
            feed.DropDownStyle = ComboBoxStyle.DropDownList;
            feed.Dock = DockStyle.Top;
            feed.Items.AddRange(new object[] { "가운데", "왼쪽", "오른쪽" });
            feed.SelectedIndex = (int)current.Feed;
            grid.Controls.Add(feed, 1, 4);
            reverse.Text = "급지 방향에 맞춰 180° 회전";
            reverse.Dock = DockStyle.Fill;
            reverse.Checked = current.Reverse;
            grid.Controls.Add(reverse, 0, 5); grid.SetColumnSpan(reverse, 2);
            var guide = MainWindow.LabelText("이동 방향은 봉투를 바르게 세워 본 기준입니다.", 9, false);
            grid.Controls.Add(guide, 0, 6); grid.SetColumnSpan(guide, 2);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
            var ok = new Button { Text = "저장", DialogResult = DialogResult.OK, Size = new Size(80, 32) };
            var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Size = new Size(80, 32) };
            buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
            grid.Controls.Add(buttons, 0, 7); grid.SetColumnSpan(buttons, 2);
            AcceptButton = ok;
            CancelButton = cancel;
            right.ValueChanged += delegate { preview(Value); };
            down.ValueChanged += delegate { preview(Value); };
            reverse.CheckedChanged += delegate { preview(Value); };
        }
    }
}
