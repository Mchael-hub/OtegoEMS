using System;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Windows.Forms;


namespace OtegoEMS
{
    // =====================================================================
    //  SHARED TYPES (EXCEPTION, COMBO ITEM, SALARY RULE)
    // =====================================================================
    /// <summary>Custom exception for validation and business-rule errors.</summary>
    public class InvalidUserInputException : Exception
    {
        public InvalidUserInputException(string message) : base(message) { }
    }

    /// <summary>ComboBox item (Value = code, Text = what the user sees).</summary>
    public class ComboItem
    {
        public string Value { get; set; }
        public string Text { get; set; }
        public override string ToString() { return Text; }
    }

    /// <summary>
    /// A new employee added by Staff gets this placeholder salary (the database needs a value above 0).
    /// The Admin sees these employees flagged as "Not set" and enters the real salary.
    /// </summary>
    public static class SalaryRules
    {
        public const decimal Pending = 0.01m;
    }

    // =====================================================================
    //  MESSAGE BOXES (UiMessage)
    // =====================================================================
    /// <summary>One place for every MessageBox so they all look the same.</summary>
    public static class UiMessage
    {
        // Opens the styled MessageDialog on top of the active form and returns the button that was clicked.
        // Called by: Info, Confirm, ShowError.
        private static DialogResult Show(string message, string title, MessageKind kind,
                                         string yesText, string noText, bool danger)
        {
            using (MessageDialog dlg = new MessageDialog(message, title, kind, yesText, noText, danger))
            {
                Form owner = Form.ActiveForm;
                return owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
            }
        }

        // Plain information box (OK button). Called by: all forms after a successful save/delete.
        public static void Info(string message)
        {
            Show(message, "Otego EMS", MessageKind.Info, "OK", null, false);
        }

        // Yes/No question. Returns true when the user clicks Yes. Called by: delete, void, and others.
        // The Yes button turns red when the message is about deleting or voiding.
        public static bool Confirm(string message)
        {
            string m = message ?? "";
            bool danger = m.IndexOf("delete", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          m.IndexOf("void", StringComparison.OrdinalIgnoreCase) >= 0;
            return Show(message, "Please confirm", MessageKind.Confirm, "Yes", "No", danger) == DialogResult.Yes;
        }

        // Same question with your own button text, e.g. Confirm("Log out now?", "Log out", false).
        // danger = true makes the main button red. Called by: logout, exit.
        public static bool Confirm(string message, string yesText, bool danger)
        {
            return Show(message, "Please confirm", MessageKind.Confirm, yesText, "Cancel", danger) == DialogResult.Yes;
        }

        // Shows any caught exception as a message box. Called by: every catch block in the forms.
        // InvalidUserInput = warning, SqlException = friendly DB message, anything else = generic error.
        public static void ShowError(Exception ex)
        {
            if (ex is InvalidUserInputException)
            {
                Show(ex.Message, "Input validation", MessageKind.Warning, "OK", null, false);
            }
            else if (ex is SqlException)
            {
                Show(DatabaseHelper.GetFriendlyError((SqlException)ex), "Database error",
                     MessageKind.Error, "OK", null, false);
            }
            else
            {
                Show("Unexpected error: " + ex.Message, "Error", MessageKind.Error, "OK", null, false);
            }
        }
    }

    // =====================================================================
    //  STYLED MESSAGE DIALOG (replaces the plain Windows MessageBox)
    // =====================================================================
    /// <summary>Which icon and color a MessageDialog uses.</summary>
    public enum MessageKind { Confirm, Info, Warning, Error }

    /// <summary>
    /// Rounded message window: colored top bar, round icon, title, message and rounded buttons.
    /// Built in code. Used only through UiMessage. Enter = main button, Esc = the other / OK.
    /// </summary>
    public class MessageDialog : Form
    {
        // Layout numbers (pixels)
        private const int DlgWidth = 440, Pad = 28, IconSize = 44, TextLeft = 88, TextWidth = 324;

        private readonly MessageKind _kind;
        private readonly string _title, _message;
        private readonly Font _titleFont, _msgFont;
        private Rectangle _titleRect, _msgRect;

        // Builds the window: measures the message, places the buttons and rounds the corners.
        // yesText = main button text (also the only button when noText is null). danger = red main button.
        public MessageDialog(string message, string title, MessageKind kind,
                             string yesText, string noText, bool danger)
        {
            _kind = kind;
            _title = title ?? "";
            _message = message ?? "";
            _titleFont = Theme.Heading(12f);
            _msgFont = Theme.Body(10f);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            BackColor = Color.White;
            DoubleBuffered = true;

            // The message is word-wrapped inside TextWidth; the window grows with its height.
            Size msg = TextRenderer.MeasureText(_message, _msgFont, new Size(TextWidth, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            _titleRect = new Rectangle(TextLeft, 28, TextWidth, 26);
            _msgRect = new Rectangle(TextLeft, 60, TextWidth, Math.Max(msg.Height, 22));
            int btnH = 38;
            int btnY = Math.Max(_msgRect.Bottom, 28 + IconSize) + 28;
            ClientSize = new Size(DlgWidth, btnY + btnH + 26);

            // Main button (right). Red when danger, blue otherwise.
            ModernButton btnMain = new ModernButton
            {
                Name = "btnDialogMain",
                Text = yesText,
                Kind = danger ? ButtonKind.Danger : ButtonKind.Primary,
                Size = new Size(noText == null ? 120 : 112, btnH),
                DialogResult = noText == null ? DialogResult.OK : DialogResult.Yes
            };
            btnMain.Location = new Point(DlgWidth - Pad - btnMain.Width, btnY);
            Controls.Add(btnMain);
            AcceptButton = btnMain;
            CancelButton = btnMain;

            // Second button (left of the main one), only for questions.
            if (noText != null)
            {
                ModernButton btnNo = new ModernButton
                {
                    Name = "btnDialogCancel",
                    Text = noText,
                    Kind = ButtonKind.Outline,
                    Size = new Size(112, btnH),
                    DialogResult = DialogResult.No
                };
                btnNo.Location = new Point(btnMain.Left - 12 - btnNo.Width, btnY);
                Controls.Add(btnNo);
                CancelButton = btnNo;
            }

            // Rounded window corners
            using (System.Drawing.Drawing2D.GraphicsPath path = Ui.RoundRect(new Rectangle(0, 0, Width, Height), 16))
                Region = new Region(path);
        }

        // Color of the top bar and icon circle for this kind of message.
        private Color KindColor()
        {
            switch (_kind)
            {
                case MessageKind.Info: return Color.FromArgb(22, 163, 74);      // green
                case MessageKind.Warning: return Color.FromArgb(217, 119, 6);   // amber
                case MessageKind.Error: return Theme.Danger;                    // red
                default: return Theme.Primary;                                  // blue
            }
        }

        // Draws the top bar, border, round icon, title and message.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = KindColor();

            using (SolidBrush bar = new SolidBrush(c))
                g.FillRectangle(bar, 0, 0, Width, 6);
            using (GraphicsPath border = Ui.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 16))
            using (Pen pen = new Pen(Theme.BorderStrong, 1f))
                g.DrawPath(pen, border);

            // Round icon (check mark is drawn as lines; the others are one character)
            Rectangle circle = new Rectangle(Pad, 28, IconSize, IconSize);
            using (SolidBrush fill = new SolidBrush(c))
                g.FillEllipse(fill, circle);
            if (_kind == MessageKind.Info)
            {
                using (Pen check = new Pen(Color.White, 3.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(check, new[]
                    {
                        new Point(circle.X + 12, circle.Y + 23),
                        new Point(circle.X + 19, circle.Y + 30),
                        new Point(circle.X + 32, circle.Y + 15)
                    });
            }
            else
            {
                string symbol = _kind == MessageKind.Confirm ? "?" : _kind == MessageKind.Warning ? "!" : "×";
                using (Font symbolFont = Theme.Heading(17f))
                    TextRenderer.DrawText(g, symbol, symbolFont, circle, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            TextRenderer.DrawText(g, _title, _titleFont, _titleRect, Theme.TextDark,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, _message, _msgFont, _msgRect, Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        // Frees the two fonts.
        protected override void Dispose(bool disposing)
        {
            if (disposing) { _titleFont.Dispose(); _msgFont.Dispose(); }
            base.Dispose(disposing);
        }
    }

    // =====================================================================
    //  THEME (COLORS, FONTS, GRID STYLE, ROUNDED CORNERS)
    // =====================================================================
    /// <summary>
    /// LIGHT THEME: 3 main colors only. Dark sidebar + one primary color + white and light gray.
    /// To change the whole look, change ONE line in Program.cs:  Theme.Use("Blue");
    /// Options: "Blue" (default), "Ocean", "Emerald", "Violet".
    /// Call Theme.Apply(this) in Form_Load and every control is styled automatically.
    /// </summary>
    public static class Theme
    {
        // ---- Color fields (filled in by Use and SetAccent) ----
        // Sidebar / headers
        public static Color Navy, NavyHover, NavyText;
        // Main accent (buttons, selected menu, charts)
        public static Color Primary, PrimaryDark, PrimaryTint;
        // Neutrals
        public static Color Background, Surface, Input, RowAlt, TextDark, Muted, Border, BorderStrong, Disabled, DisabledText;
        // Delete and errors only
        public static Color Danger, DangerDark, DangerTint;

        // Default theme at startup. Program.cs may call Theme.Use(...) again to switch.
        static Theme()
        {
            Use("Blue");
        }

        // Picks the color set by name (Blue/Ocean/Emerald/Violet) and fills the neutral and danger colors.
        // Called by: static constructor, Program.cs.  Calls: SetAccent.
        public static void Use(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            switch (n)
            {
                case "ocean":
                    SetAccent("#1F3A5F", "#2B4C7E", "#DCE6F2", "#0E9F8E", "#0B7F72", "#E6F6F3");
                    break;
                case "emerald":
                    SetAccent("#0F2A24", "#1B3F37", "#D1E7E1", "#059669", "#047857", "#ECFDF5");
                    break;
                case "violet":
                    SetAccent("#1E1B4B", "#2E2A6B", "#DDD9F5", "#7C3AED", "#6D28D9", "#F5F3FF");
                    break;
                default:
                    SetAccent("#0F172A", "#1E293B", "#CBD5E1", "#2563EB", "#1D4ED8", "#EFF6FF");
                    break;
            }

            Surface = Color.White;
            Background = ColorTranslator.FromHtml("#F1F5F9");
            Input = ColorTranslator.FromHtml("#F8FAFC");
            RowAlt = ColorTranslator.FromHtml("#F8FAFC");
            TextDark = ColorTranslator.FromHtml("#1E293B");
            Muted = ColorTranslator.FromHtml("#64748B");
            Border = ColorTranslator.FromHtml("#E2E8F0");
            BorderStrong = ColorTranslator.FromHtml("#CBD5E1");
            Disabled = ColorTranslator.FromHtml("#E5E7EB");
            DisabledText = ColorTranslator.FromHtml("#9CA3AF");
            Danger = ColorTranslator.FromHtml("#DC2626");
            DangerDark = ColorTranslator.FromHtml("#B91C1C");
            DangerTint = ColorTranslator.FromHtml("#FEF2F2");
        }

        // Sets the 6 accent colors (sidebar + primary) from hex strings. Called by: Use.
        private static void SetAccent(string navy, string navyHover, string navyText,
                                      string primary, string primaryDark, string tint)
        {
            Navy = ColorTranslator.FromHtml(navy);
            NavyHover = ColorTranslator.FromHtml(navyHover);
            NavyText = ColorTranslator.FromHtml(navyText);
            Primary = ColorTranslator.FromHtml(primary);
            PrimaryDark = ColorTranslator.FromHtml(primaryDark);
            PrimaryTint = ColorTranslator.FromHtml(tint);
        }

        // =====================================================================
        //  FONTS
        // =====================================================================
        // ---- Fonts
        // Normal Segoe UI font of the given size.
        public static Font Body(float size)
        {
            return new Font("Segoe UI", size);
        }

        // Semibold Segoe UI font used for titles and grid headers.
        public static Font Heading(float size)
        {
            return new Font("Segoe UI Semibold", size);
        }

        // Avoid rounding the same control twice
        private static readonly ConditionalWeakTable<Control, object> _rounded =
            new ConditionalWeakTable<Control, object>();

        // =====================================================================
        //  APPLY THEME TO CONTROLS
        // =====================================================================
        // Styles every control inside root (recursive). Call once in each Form_Load: Theme.Apply(this).
        // Calls: Style for each control.
        public static void Apply(Control root)
        {
            if (root is Form)
            {
                root.BackColor = Background;
                root.ForeColor = TextDark;
            }
            foreach (Control c in root.Controls)
            {
                Style(c);
                if (c.HasChildren) Apply(c);
            }
        }

        // Styles ONE control by its type (Button, TextBox, ComboBox, grid, panel, label...).
        // Custom controls and Tag = keep/bg/caption/modern/skip are left alone.
        private static void Style(Control c)
        {
            // Custom controls draw themselves
            if (c is ModernButton || c is ModernCombo || c is InputBox || c is ErrorFrame || c is NavButton) return;

            // Tag = "keep": leave this control exactly as created (e.g. colored accent strips)
            if ((c.Tag as string) == "keep") return;

            // Layout containers that must show the gray page background (Tag = "bg")
            if ((c.Tag as string) == "bg") { c.BackColor = Background; return; }

            if (c is Button)
            {
                StyleButton((Button)c);
            }
            else if (c is TextBox)
            {
                if ((c.Tag as string) == "modern") return;
                c.BackColor = Input;
                c.ForeColor = TextDark;
                ((TextBox)c).BorderStyle = BorderStyle.FixedSingle;
            }
            else if (c is ComboBox)
            {
                ComboBox cb = (ComboBox)c;
                cb.FlatStyle = FlatStyle.Flat;
                cb.BackColor = Input;
                cb.ForeColor = TextDark;
            }
            else if (c is DateTimePicker)
            {
                DateTimePicker d = (DateTimePicker)c;
                d.CalendarMonthBackground = Color.White;
                d.CalendarForeColor = TextDark;
                d.CalendarTitleBackColor = Primary;
                d.CalendarTitleForeColor = Color.White;
            }
            else if (c is DataGridView)
            {
                StyleGrid((DataGridView)c);
            }
            else if (c is PictureBox)
            {
                PictureBox p = (PictureBox)c;
                p.BackColor = Input;
                p.BorderStyle = BorderStyle.FixedSingle;
                p.SizeMode = PictureBoxSizeMode.Zoom;
            }
            else if (c is GroupBox)
            {
                c.BackColor = Surface;
                c.ForeColor = Navy;
            }
            else if (c is Panel)
            {
                c.BackColor = Surface;
            }
            else if (c is Label)
            {
                c.BackColor = Color.Transparent;
                if ((c.Tag as string) == "caption") return;   // keep the muted caption color
                c.ForeColor = TextDark;
            }
        }

        // Only used for plain Buttons that are not ModernButton (rare)
        // Called by: Style (plain Buttons only).
        private static void StyleButton(Button b)
        {
            if (b.Tag != null && b.Tag.ToString() == "skip") return;

            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = PrimaryDark;
            b.BackColor = Primary;
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
        }

        // =====================================================================
        //  GRID STYLE
        // =====================================================================
        // Standard look for every DataGridView: header color, read-only, full-row select, alternating rows.
        // Called by: Style.
        public static void StyleGrid(DataGridView g)
        {
            g.EnableHeadersVisualStyles = false;
            g.BackgroundColor = Surface;
            g.BorderStyle = BorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Border;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;

            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersDefaultCellStyle.BackColor = Navy;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Font = Heading(9.5f);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Navy;
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ColumnHeadersHeight = 38;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            g.DefaultCellStyle.BackColor = Surface;
            g.DefaultCellStyle.ForeColor = TextDark;
            g.DefaultCellStyle.Font = Body(9.5f);
            g.DefaultCellStyle.SelectionBackColor = PrimaryTint;
            g.DefaultCellStyle.SelectionForeColor = TextDark;
            g.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = RowAlt;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = PrimaryTint;
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = TextDark;
            g.RowTemplate.Height = 32;
        }


        // =====================================================================
        //  GRID COLUMN SIZING (FitColumns)
        // =====================================================================
        // Grids that already have the resize hook
        private static readonly ConditionalWeakTable<DataGridView, object> _fitHooked =
            new ConditionalWeakTable<DataGridView, object>();

        /// <summary>
        /// Call this AFTER setting grid.DataSource.
        /// - Columns hug their content (no big gaps) and the last column takes the remaining width.
        /// - If the grid is too narrow, ALL columns shrink together so nothing needs a horizontal scrollbar.
        /// - Numbers are aligned and headers get readable names.
        /// </summary>
        // Main entry. Called by: forms after setting grid.DataSource (e.g. BindGrid, GenerateReport).
        // Calls: NiceHeader, MeasureColumn, ApplyFit. Hooks SizeChanged once per grid so it re-fits on resize.
        public static void FitColumns(DataGridView g)
        {
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            g.ScrollBars = ScrollBars.Vertical;

            foreach (DataGridViewColumn c in g.Columns)
            {
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                c.MinimumWidth = 40;
                if (!c.Visible) continue;

                if (c.HeaderText == c.Name) c.HeaderText = NiceHeader(c.Name);

                // Everything left-aligned (header and cells) so the table looks uniform
                c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            }

            // Measure the text of every column ourselves (works even before the grid is shown)
            DataGridViewColumn last = null;
            foreach (DataGridViewColumn c in g.Columns)
            {
                if (!c.Visible) continue;
                c.Tag = MeasureColumn(g, c);
                last = c;
            }
            if (last != null)
            {
                last.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                last.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            }

            ApplyFit(g);

            object marker;
            if (!_fitHooked.TryGetValue(g, out marker))
            {
                _fitHooked.Add(g, new object());
                g.SizeChanged += (s, e) => ApplyFit(g);
            }
        }

        // Returns the width a column needs (header or widest of first 300 cells). Called by: FitColumns.
        private static int MeasureColumn(DataGridView g, DataGridViewColumn c)
        {
            Font headFont = g.ColumnHeadersDefaultCellStyle.Font ?? g.Font;
            Font cellFont = g.DefaultCellStyle.Font ?? g.Font;
            TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

            int widest = TextRenderer.MeasureText(c.HeaderText ?? "", headFont, new Size(int.MaxValue, 100), flags).Width;

            int limit = Math.Min(g.Rows.Count, 300);
            for (int i = 0; i < limit; i++)
            {
                object v = g.Rows[i].Cells[c.Index].Value;
                if (v == null || v == DBNull.Value) continue;

                string text;
                string fmt = c.DefaultCellStyle.Format;
                if (!string.IsNullOrEmpty(fmt) && v is IFormattable)
                    text = ((IFormattable)v).ToString(fmt, System.Globalization.CultureInfo.CurrentCulture);
                else
                    text = v.ToString();

                int w = TextRenderer.MeasureText(text, cellFont, new Size(int.MaxValue, 100), flags).Width;
                if (w > widest) widest = w;
            }

            // text + cell padding + a little breathing room
            return widest + g.DefaultCellStyle.Padding.Horizontal + 16;
        }

        // Applies the measured widths using the grid's current width. Called by: FitColumns, grid SizeChanged.
        private static void ApplyFit(DataGridView g)
        {
            int avail = g.ClientSize.Width;
            if (avail <= 0) return;

            int total = 0;
            DataGridViewColumn last = null;
            foreach (DataGridViewColumn c in g.Columns)
            {
                if (!c.Visible || !(c.Tag is int)) continue;
                total += (int)c.Tag;
                last = c;
            }
            if (last == null) return;

            if (total <= avail)
            {
                // Everything fits: snug columns, last one fills the rest
                foreach (DataGridViewColumn c in g.Columns)
                {
                    if (!c.Visible || !(c.Tag is int)) continue;
                    c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                    c.Width = (int)c.Tag;
                }
                last.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                last.MinimumWidth = (int)last.Tag;
            }
            else
            {
                int deficit = total - avail;

                // Take the missing width from the widest column only (usually the name),
                // so short columns like ID, Age and Salary are never cut.
                DataGridViewColumn widest = null;
                foreach (DataGridViewColumn c in g.Columns)
                {
                    if (!c.Visible || !(c.Tag is int)) continue;
                    if (widest == null || (int)c.Tag > (int)widest.Tag) widest = c;
                }

                if ((int)widest.Tag - deficit >= 90)
                {
                    foreach (DataGridViewColumn c in g.Columns)
                    {
                        if (!c.Visible || !(c.Tag is int)) continue;
                        c.MinimumWidth = 40;
                        c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                        c.Width = (int)c.Tag;
                    }
                    widest.Width = (int)widest.Tag - deficit;
                    last.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                }
                else
                {
                    // Very narrow: shrink every column in proportion (no horizontal scrollbar)
                    foreach (DataGridViewColumn c in g.Columns)
                    {
                        if (!c.Visible || !(c.Tag is int)) continue;
                        c.MinimumWidth = 40;
                        c.FillWeight = (int)c.Tag;
                        c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                    }
                }
            }
        }

        // =====================================================================
        //  HELPERS
        // =====================================================================
        // Turns a DB column name into a readable header (EmpID -> Employee ID). Called by: FitColumns.
        private static string NiceHeader(string name)
        {
            switch (name)
            {
                case "EmpID": return "Employee ID";
                case "FullName": return "Name";
                case "FullAddress": return "Address";
                case "DeptCode": return "Department Code";
                case "DeptName": return "Department";
                case "PosCode": return "Position Code";
                case "PosName": return "Position";
                case "DOB": return "Date of Birth";
                case "EmpCount": return "Employees";
                case "TurningAge": return "Turning";
                case "AuditID": return "No.";
                case "ActionBy": return "Performed By";
                case "ActionDate": return "Date and Time";
                case "ActionType": return "Action";
                case "TableName": return "Module";
                case "RecordID": return "Record";
            }
            return System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
        }

        // =====================================================================
        //  ROUNDED CORNERS
        // =====================================================================
        /// <summary>Rounded corners for panels and cards (uses Region).</summary>
        public static void RoundCorners(Control c, int radius)
        {
            object marker;
            if (_rounded.TryGetValue(c, out marker)) return;
            _rounded.Add(c, new object());

            Action apply = () =>
            {
                if (c.Width <= 2 || c.Height <= 2) return;
                int d = radius * 2;
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddArc(0, 0, d, d, 180, 90);
                    p.AddArc(c.Width - d - 1, 0, d, d, 270, 90);
                    p.AddArc(c.Width - d - 1, c.Height - d - 1, d, d, 0, 90);
                    p.AddArc(0, c.Height - d - 1, d, d, 90, 90);
                    p.CloseFigure();
                    c.Region = new Region(p);
                }
            };

            c.SizeChanged += (s, e) => apply();
            apply();
        }
    }
}