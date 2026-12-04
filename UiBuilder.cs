using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// ===== FILE: 17_UiBuilder.cs =====
// Custom-drawn controls (ModernButton, ModernCombo, InputBox, ErrorFrame, NavButton, CardPanel)
// and the Ui helper that builds fields/rows in code. Used by almost all forms.
namespace OtegoEMS
{
    // =====================================================================
    //  BUTTONS
    // =====================================================================
    // Button styles: Primary = filled, Outline = border only, Danger = red.
    public enum ButtonKind { Primary, Outline, Danger }

    /// <summary>Flat rounded button. Primary = filled, Outline = border only, Danger = red.</summary>
    public class ModernButton : Button
    {
        // _hover / _down = mouse state, so OnPaint can pick the color.
        private bool _hover;
        private bool _down;

        // Style of the button (see KindFor).
        public ButtonKind Kind { get; set; }
        // Corner radius in pixels (used by Ui.RoundRect).
        public int Radius { get; set; }

        // Constructor: turns on custom painting and sets the default look.
        public ModernButton()
        {
            Kind = ButtonKind.Primary;
            Radius = 10;
            // SetStyle: UserPaint = we draw it ourselves; AllPaintingInWmPaint + OptimizedDoubleBuffer = no flicker; ResizeRedraw = repaint on resize.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 10f);
        }

        /// <summary>Which style a button gets, based on its name.</summary>
        // Picks the style from the button Name (Delete = red, Clear/Export/Print/etc = outline). Used by Ui.Btn.
        public static ButtonKind KindFor(string name)
        {
            string n = name ?? "";
            if (n.IndexOf("Delete", StringComparison.OrdinalIgnoreCase) >= 0) return ButtonKind.Danger;
            string[] outline = { "Clear", "ShowAll", "Upload", "Export", "Print", "Logout", "Cancel" };
            foreach (string o in outline)
            {
                if (n.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0) return ButtonKind.Outline;
            }
            return ButtonKind.Primary;
        }

        // Hide the dotted focus rectangle so it does not spoil the custom look.
        protected override bool ShowFocusCues { get { return false; } }

        // ---- Mouse/state events: update flags and repaint ----
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        // Custom painting: choose colors by state, draw rounded background, then centered text.
        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.BackOf(this));

            // back = fill color, fore = text color, border = outline color
            Color back, fore, border;
            if (!Enabled)
            {
                back = Theme.Disabled; fore = Theme.DisabledText; border = Theme.Disabled;
            }
            else if (Kind == ButtonKind.Outline)
            {
                back = (_hover || _down) ? Theme.PrimaryTint : Color.White;
                fore = Theme.Primary;
                border = Theme.Primary;
            }
            else if (Kind == ButtonKind.Danger)
            {
                back = (_hover || _down) ? Theme.DangerDark : Theme.Danger;
                fore = Color.White;
                border = back;
            }
            else
            {
                back = (_hover || _down) ? Theme.PrimaryDark : Theme.Primary;
                fore = Color.White;
                border = back;
            }

            // Minus 1 so the border is not cut off at the edge.
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundRect(r, Radius))
            using (Pen pen = new Pen(border, 1f))
            {
                // Filled buttons (blue / red) get a soft top-to-bottom shine; others stay flat.
                if (Enabled && Kind != ButtonKind.Outline && r.Width > 2 && r.Height > 2)
                {
                    Color top = Color.FromArgb(
                        back.R + (255 - back.R) / 10, back.G + (255 - back.G) / 10, back.B + (255 - back.B) / 10);
                    using (LinearGradientBrush shine = new LinearGradientBrush(r, top, back, 90f))
                        g.FillPath(shine, path);
                }
                else
                {
                    using (SolidBrush fill = new SolidBrush(back))
                        g.FillPath(fill, path);
                }
                g.DrawPath(pen, path);
            }

            // While pressed, the text moves 1 pixel down (button feels "pushed").
            Rectangle textRect = ClientRectangle;
            if (_down && Enabled) textRect.Offset(0, 1);

            // TextRenderer (not DrawString) so the text looks like normal WinForms text.
            TextRenderer.DrawText(g, Text, Font, textRect, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // =====================================================================
    //  INPUT CONTROLS (red error look)
    // =====================================================================
    /// <summary>Clean drop-down list: rounded border, chevron arrow, highlighted items.</summary>
    /// <summary>A control that can show a red "invalid" look.</summary>
    // Implemented by controls that can show the red look. ErrorMarker works through this.
    public interface IErrorHost
    {
        // Red look on/off (interface member).
        bool HasError { get; set; }
    }

    /// <summary>Owner-drawn ComboBox: rounded border, chevron arrow, supports the red error look.</summary>
    public class ModernCombo : ComboBox, IErrorHost
    {
        // _hover = mouse over; _hasError = red validation look.
        private bool _hover;
        private bool _hasError;

        // Red look on/off; repaints only when the value changes. Set by ErrorMarker.
        public bool HasError
        {
            get { return _hasError; }
            set { if (_hasError != value) { _hasError = value; Invalidate(); } }
        }

        // Constructor: custom painting, DropDownList only, owner-drawn items.
        public ModernCombo()
        {
            // SetStyle: UserPaint = we draw it ourselves; AllPaintingInWmPaint + OptimizedDoubleBuffer = no flicker; ResizeRedraw = repaint on resize.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            Font = new Font("Segoe UI", 10f);
            ItemHeight = Font.Height + 8;
            Cursor = Cursors.Hand;
        }

        // ---- State events: repaint so the border follows hover/focus/drop-down ----
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnDropDown(EventArgs e) { Invalidate(); base.OnDropDown(e); }
        protected override void OnDropDownClosed(EventArgs e) { Invalidate(); base.OnDropDownClosed(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        // Choosing a value clears the red error look.
        protected override void OnSelectedIndexChanged(EventArgs e) { _hasError = false; Invalidate(); base.OnSelectedIndexChanged(e); }
        protected override void OnDataSourceChanged(EventArgs e) { Invalidate(); base.OnDataSourceChanged(e); }

        // Custom painting of the closed combo: rounded box, selected text, chevron arrow.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.BackOf(this));

            // Colors by state: error = red, focus/open = primary, hover = stronger border.
            Color back = Enabled ? Color.White : Theme.RowAlt;
            Color border = (Focused || DroppedDown) ? Theme.Primary : (_hover ? Theme.BorderStrong : Theme.Border);
            if (_hasError) { back = Theme.DangerTint; border = Theme.Danger; }

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundRect(r, 6))
            using (SolidBrush fill = new SolidBrush(back))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            // Text area leaves room on the right for the arrow.
            string text = (SelectedIndex >= 0 && SelectedItem != null) ? GetItemText(SelectedItem) : "";
            Rectangle tr = new Rectangle(10, 0, Math.Max(Width - 36, 10), Height);
            TextRenderer.DrawText(g, text, Font, tr, Enabled ? Theme.TextDark : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Chevron arrow: 3 points forming a V, centered at (cx, cy).
            int cx = Width - 18;
            int cy = Height / 2;
            using (Pen arrow = new Pen(Enabled ? Theme.Muted : Theme.DisabledText, 1.8f))
            {
                g.DrawLines(arrow, new Point[]
                {
                    new Point(cx - 4, cy - 2),
                    new Point(cx, cy + 2),
                    new Point(cx + 4, cy - 2)
                });
            }
        }

        // Draws each item of the open drop-down list (selected item = primary color).
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush b = new SolidBrush(selected ? Theme.Primary : Color.White))
            {
                e.Graphics.FillRectangle(b, e.Bounds);
            }

            Rectangle tr = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, tr,
                selected ? Color.White : Theme.TextDark,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    // ---- InputBox: TextBox wrapper with rounded border ----
    /// <summary>Text box with a rounded border that turns to the primary color when focused.</summary>
    public class InputBox : Panel, IErrorHost
    {
        // _focus = inner textbox has focus; _hasError = red validation look.
        private bool _focus;
        private bool _hasError;

        // Red look on/off; also updates the fill colors. Set by ErrorMarker.
        public bool HasError
        {
            get { return _hasError; }
            set { if (_hasError != value) { _hasError = value; SyncLook(); } }
        }

        // The real TextBox inside this panel (read Text from this).
        public TextBox Inner { get; private set; }

        // Constructor: wraps the TextBox, removes its own border and hooks focus/text events.
        public InputBox(TextBox tb)
        {
            Inner = tb;
            // SetStyle: UserPaint = we draw it ourselves; AllPaintingInWmPaint + OptimizedDoubleBuffer = no flicker; ResizeRedraw = repaint on resize.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            tb.BorderStyle = BorderStyle.None;
            tb.ForeColor = Theme.TextDark;
            // Tag "modern" = this textbox is already wrapped (other code can skip it).
            tb.Tag = "modern";
            tb.ReadOnlyChanged += (s, e) => SyncLook();
            tb.TextChanged += (s, e) => { HasError = false; };     // red look goes away once the user types
            tb.GotFocus += (s, e) => { _focus = true; Invalidate(); };
            tb.LostFocus += (s, e) => { _focus = false; Invalidate(); };

            Height = tb.Multiline ? tb.Height + 14 : 32;     // same height as ModernCombo
            Controls.Add(tb);
            SyncLook();
            LayoutInner();
        }

        // Fill color of the box: red tint if error, gray if read-only, else white.
        // Read-only boxes get a soft gray fill (box and text area the same color)
        private Color FillColor
        {
            get { return _hasError ? Theme.DangerTint : (Inner.ReadOnly ? Theme.Input : Color.White); }
        }

        // Applies the fill color to both the panel and the inner textbox, then repaints.
        private void SyncLook()
        {
            BackColor = FillColor;
            Inner.BackColor = FillColor;
            Invalidate();
        }

        // Places the inner TextBox inside the panel (centered vertically unless multiline).
        private void LayoutInner()
        {
            // 10px padding on both sides
            int w = Math.Max(Width - 24, 20);
            if (Inner.Multiline)
            {
                Inner.SetBounds(10, 7, w, Math.Max(Height - 14, 20));
            }
            else
            {
                Inner.Width = w;
                Inner.Location = new Point(10, Math.Max((Height - Inner.Height) / 2, 0));
            }
        }

        // Re-layout the inner textbox whenever the panel is resized.
        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutInner();
        }

        // Clicking anywhere on the panel focuses the textbox.
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Inner.Focus();
        }

        // Custom painting: rounded border; red if error, primary if focused (and editable), else normal.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.BackOf(this));

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundRect(r, 6))
            using (SolidBrush fill = new SolidBrush(FillColor))
            using (Pen pen = new Pen(_hasError ? Theme.Danger : ((_focus && !Inner.ReadOnly) ? Theme.Primary : Theme.Border), 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // ---- ErrorFrame: red frame for DateTimePicker ----
    /// <summary>Frame around a DateTimePicker so it can also show the red "invalid" look.</summary>
    public class ErrorFrame : Panel, IErrorHost
    {
        // _hasError = red validation look.
        private bool _hasError;
        // The DateTimePicker inside this frame.
        public DateTimePicker Picker { get; private set; }

        // Red look on/off. Set by ErrorMarker.
        public bool HasError
        {
            get { return _hasError; }
            set { if (_hasError != value) { _hasError = value; Invalidate(); } }
        }

        // Constructor: wraps the picker; changing the date clears the red look.
        public ErrorFrame(DateTimePicker dtp)
        {
            Picker = dtp;
            // SetStyle: UserPaint = we draw it ourselves; AllPaintingInWmPaint + OptimizedDoubleBuffer = no flicker; ResizeRedraw = repaint on resize.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            dtp.ValueChanged += (s, e) => { HasError = false; };
            Height = 32;                                    // same height as the other inputs
            Controls.Add(dtp);
            LayoutInner();
        }

        // Stretches the picker to fill the frame, centered vertically.
        private void LayoutInner()
        {
            // Same left/right edges as the text boxes and combos, centered vertically
            Picker.SetBounds(0, Math.Max((Height - Picker.Height) / 2, 0), Math.Max(Width, 20), Picker.Height);
        }

        // Re-layout the picker whenever the frame is resized.
        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            LayoutInner();
        }

        // Draws only on error (red rounded box); otherwise just the background.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.BackOf(this));
            if (!_hasError) return;

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundRect(r, 6))
            using (SolidBrush fill = new SolidBrush(Theme.DangerTint))
            using (Pen pen = new Pen(Theme.Danger, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // =====================================================================
    //  VALIDATION (ErrorMarker)
    // =====================================================================
    /// <summary>
    /// Replaces the red ErrorProvider icons: an invalid field turns red (border + soft red fill),
    /// and goes back to normal as soon as the user fixes it. Hover a red field to read the message.
    /// Same methods as ErrorProvider, so the forms barely change.
    /// </summary>
    // Tracks which controls are red; works with any IErrorHost.
    public class ErrorMarker
    {
        // Controls currently marked red, so Clear() can reset them all.
        private readonly System.Collections.Generic.List<Control> _marked = new System.Collections.Generic.List<Control>();
        // One shared ToolTip shows the error message when hovering a red field.
        private static readonly ToolTip _tip = new ToolTip();

        public Control ContainerControl { get; set; }                 // kept for compatibility
        public ErrorBlinkStyle BlinkStyle { get; set; }               // kept for compatibility
        public void SetIconPadding(Control c, int padding) { }        // kept for compatibility

        // Finds the IErrorHost of a control (the control itself, or its wrapper parent).
        private static IErrorHost HostOf(Control c)
        {
            IErrorHost h = c as IErrorHost;
            if (h == null && c.Parent != null) h = c.Parent as IErrorHost;
            return h;
        }

        // Red-field flow: empty message = clear red look + tooltip; with message = turn red, set tooltip, remember the control.
        public void SetError(Control c, string message)
        {
            IErrorHost h = HostOf(c);
            if (string.IsNullOrEmpty(message))
            {
                if (h != null) h.HasError = false;
                _tip.SetToolTip(c, null);
                return;
            }

            if (h != null) h.HasError = true;
            _tip.SetToolTip(c, message);
            Control host = h as Control;
            if (host != null && host != c) _tip.SetToolTip(host, message);
            if (!_marked.Contains(c)) _marked.Add(c);
        }

        // Resets every control marked red by SetError (call before a new validation round).
        public void Clear()
        {
            foreach (Control c in _marked)
            {
                IErrorHost h = HostOf(c);
                if (h != null) h.HasError = false;
                _tip.SetToolTip(c, null);
                Control host = h as Control;
                if (host != null && host != c) _tip.SetToolTip(host, null);
            }
            _marked.Clear();
        }
    }

    // =====================================================================
    //  SIDEBAR MENU
    // =====================================================================
    // Icons available for the sidebar (drawn by NavIcons).
    public enum NavIcon { Dashboard, Employees, Departments, Positions, Attendance, Payroll, Reports, Admin, Logout, Exit }

    /// <summary>Sidebar menu button: icon + text, rounded highlight for the active page and on hover.</summary>
    public class NavButton : Button
    {
        // _hover = mouse over; _active = this is the current page.
        private bool _hover;
        private bool _active;

        // Which icon to draw.
        public NavIcon Icon { get; set; }

        // Marks the button as the current page (highlighted).
        public bool Active
        {
            get { return _active; }
            set { _active = value; Invalidate(); }
        }

        // Danger = true: the hover color is soft red (used by the Exit button).
        public bool Danger { get; set; }

        // Blends color a toward color b by t (0 = a, 1 = b). Used for the gradient and hover colors.
        private static Color Mix(Color a, Color b, double t)
        {
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        // Constructor: custom painting, fixed height 48.
        public NavButton()
        {
            // SetStyle: UserPaint = we draw it ourselves; AllPaintingInWmPaint + OptimizedDoubleBuffer = no flicker; ResizeRedraw = repaint on resize.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            Height = 48;
            Font = new Font("Segoe UI", 10.5f);
        }

        // Hide the dotted focus rectangle.
        protected override bool ShowFocusCues { get { return false; } }

        // ---- State events: repaint on hover/text change ----
        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        // Custom painting: navy background, rounded highlight pill, icon on the left, text on the right.
        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Navy);

            // Pill = highlight area, with small margins around the button.
            Rectangle pill = new Rectangle(14, 3, Width - 29, Height - 7);
            Color dangerText = Color.FromArgb(252, 165, 165);
            if (_active)
            {
                // Active page: blue gradient pill (left a bit darker) with a white marker bar on the left edge.
                using (GraphicsPath path = Ui.RoundRect(pill, 12))
                using (LinearGradientBrush gb = new LinearGradientBrush(pill,
                    Mix(Theme.Primary, Color.Black, 0.18), Mix(Theme.Primary, Color.White, 0.12), 0f))
                {
                    g.FillPath(gb, path);
                }
                using (GraphicsPath bar = Ui.RoundRect(new Rectangle(3, pill.Y + (pill.Height - 24) / 2, 5, 24), 2))
                using (SolidBrush wb = new SolidBrush(Color.White))
                {
                    g.FillPath(wb, bar);
                }
            }
            else if (_hover)
            {
                using (GraphicsPath path = Ui.RoundRect(pill, 12))
                using (SolidBrush b = new SolidBrush(Danger ? Mix(Theme.Navy, Color.FromArgb(220, 38, 38), 0.28) : Theme.NavyHover))
                {
                    g.FillPath(b, path);
                }
            }

            // White text when highlighted, soft navy text otherwise (soft red on a Danger hover).
            Color fg = (_active || _hover) ? Color.White : Theme.NavyText;
            if (_hover && !_active && Danger) fg = dangerText;

            // Icon is 20x20, centered vertically inside the pill.
            Rectangle iconRect = new Rectangle(pill.X + 18, pill.Y + (pill.Height - 20) / 2, 20, 20);
            NavIcons.Draw(g, Icon, iconRect, fg);

            // Text starts after the icon.
            Rectangle textRect = new Rectangle(pill.X + 54, pill.Y, pill.Width - 62, pill.Height);
            using (Font f = new Font(_active ? "Segoe UI Semibold" : "Segoe UI", 10.5f))
            {
                TextRenderer.DrawText(g, Text, f, textRect, fg,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>Simple line icons drawn in code (no image files needed).</summary>
    public static class NavIcons
    {
        // Draws one icon by NavIcon value inside rectangle r with color c. Used by NavButton.OnPaint.
        public static void Draw(Graphics g, NavIcon icon, Rectangle r, Color c)
        {
            float x = r.X, y = r.Y, w = r.Width, h = r.Height;
            using (Pen p = new Pen(c, 1.7f))
            using (SolidBrush fill = new SolidBrush(c))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;

                // One case per icon: simple lines, rectangles and arcs.
                switch (icon)
                {
                    case NavIcon.Dashboard:
                        {
                            float s = (w - 4) / 2f;
                            g.DrawRectangle(p, x + 1, y + 1, s - 1, s - 1);
                            g.DrawRectangle(p, x + s + 4, y + 1, s - 1, s - 1);
                            g.DrawRectangle(p, x + 1, y + s + 4, s - 1, s - 1);
                            g.DrawRectangle(p, x + s + 4, y + s + 4, s - 1, s - 1);
                            break;
                        }
                    case NavIcon.Employees:
                        g.DrawEllipse(p, x + w / 2 - 4, y + 1, 8, 8);
                        g.DrawArc(p, x + 2, y + 11, w - 4, 14, 180, 180);
                        break;
                    case NavIcon.Departments:
                        g.DrawRectangle(p, x + 3, y + 1, w - 6, h - 3);
                        g.FillRectangle(fill, x + 6.5f, y + 5, 2.5f, 2.5f);
                        g.FillRectangle(fill, x + 11, y + 5, 2.5f, 2.5f);
                        g.FillRectangle(fill, x + 6.5f, y + 10, 2.5f, 2.5f);
                        g.FillRectangle(fill, x + 11, y + 10, 2.5f, 2.5f);
                        break;
                    case NavIcon.Positions:
                        g.DrawRectangle(p, x + 1, y + 6, w - 2, h - 9);
                        g.DrawLines(p, new PointF[] {
                            new PointF(x + 6, y + 6), new PointF(x + 6, y + 3),
                            new PointF(x + w - 6, y + 3), new PointF(x + w - 6, y + 6) });
                        g.DrawLine(p, x + 1, y + 11, x + w - 1, y + 11);
                        break;
                    case NavIcon.Attendance:
                        g.DrawRectangle(p, x + 1, y + 3, w - 2, h - 5);
                        g.DrawLine(p, x + 1, y + 8, x + w - 1, y + 8);
                        g.DrawLine(p, x + 6, y + 1, x + 6, y + 5);
                        g.DrawLine(p, x + w - 6, y + 1, x + w - 6, y + 5);
                        g.FillRectangle(fill, x + 5, y + 11, 3, 3);
                        g.FillRectangle(fill, x + 10, y + 11, 3, 3);
                        break;
                    case NavIcon.Admin:
                        for (int k = 0; k < 3; k++)
                        {
                            float ly = y + 4 + k * 6;
                            g.DrawLine(p, x + 1, ly, x + w - 1, ly);
                            g.FillEllipse(fill, x + 3 + k * 5, ly - 2.5f, 5, 5);
                        }
                        break;
                    case NavIcon.Payroll:
                        g.DrawRectangle(p, x + 1, y + 4, w - 2, h - 8);
                        g.DrawEllipse(p, x + w / 2 - 3.5f, y + h / 2 - 3.5f, 7, 7);
                        g.FillRectangle(fill, x + 4, y + h / 2 - 1, 2, 2);
                        g.FillRectangle(fill, x + w - 6, y + h / 2 - 1, 2, 2);
                        break;
                    case NavIcon.Reports:
                        g.DrawRectangle(p, x + 2, y + 10, 4, 8);
                        g.DrawRectangle(p, x + 8, y + 3, 4, 15);
                        g.DrawRectangle(p, x + 14, y + 7, 4, 11);
                        break;
                    case NavIcon.Logout:
                        g.DrawLines(p, new PointF[] {
                            new PointF(x + 8, y + 2), new PointF(x + 2, y + 2),
                            new PointF(x + 2, y + h - 2), new PointF(x + 8, y + h - 2) });
                        g.DrawLine(p, x + 7, y + h / 2, x + w - 2, y + h / 2);
                        g.DrawLines(p, new PointF[] {
                            new PointF(x + w - 7, y + h / 2 - 4), new PointF(x + w - 2, y + h / 2),
                            new PointF(x + w - 7, y + h / 2 + 4) });
                        break;
                    case NavIcon.Exit:
                        g.DrawArc(p, x + 3, y + 3, w - 6, h - 6, -55, 290);
                        g.DrawLine(p, x + w / 2, y + 1, x + w / 2, y + h / 2 - 1);
                        break;
                }
            }
        }
    }

    // =====================================================================
    //  CARD PANEL
    // =====================================================================
    /// <summary>White rounded card with a thin border. Put grids and forms inside it.</summary>
    public class CardPanel : Panel
    {
        // Corner radius of the card.
        public int Radius { get; set; }

        // Constructor: custom painting, white background.
        public CardPanel()
        {
            Radius = 10;
            // SetStyle: UserPaint = we draw it ourselves; AllPaintingInWmPaint + OptimizedDoubleBuffer = no flicker; ResizeRedraw = repaint on resize.
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        // Custom painting: white rounded rectangle with thin border.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.BackOf(this));

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundRect(r, Radius))
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen pen = new Pen(Theme.Border, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // =====================================================================
    //  UI HELPERS (Ui)
    // =====================================================================
    /// <summary>Small helpers to build controls in code (replaces drag-and-drop).</summary>
    public static class Ui
    {
        // Rounded-rectangle path: 4 corner arcs (90 degrees each) joined together; d = diameter of the corner circle.
        // Used by all custom controls in this file.
        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            // Arcs go clockwise: top-left, top-right, bottom-right, bottom-left.
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Background color of the parent, used so rounded corners blend in.</summary>
        // Parent color is used to clear the control, so the rounded corners blend in.
        public static Color BackOf(Control c)
        {
            Color pc = (c.Parent != null) ? c.Parent.BackColor : Theme.Surface;
            if (pc.A < 255) pc = Theme.Surface;
            return pc;
        }

        /// <summary>
        /// Staff accounts are view-only: hides the action buttons and locks every input,
        /// except the controls listed in "keep" (for example the search box).
        /// Does nothing for Admin.
        /// </summary>
        // ---- View-only mode (Staff accounts) ----
        // Called by forms after Build; Admin is skipped.
        public static void ApplyViewOnly(Control root, Control[] hide, params Control[] keep)
        {
            if (Session.IsAdmin) return;

            foreach (Control c in hide)
            {
                if (c != null) c.Visible = false;
            }
            LockInputs(root, new System.Collections.Generic.List<Control>(keep));
        }

        // Recursively sets TextBoxes to read-only and combos/date pickers to disabled (skips controls in keep).
        private static void LockInputs(Control parent, System.Collections.Generic.List<Control> keep)
        {
            foreach (Control c in parent.Controls)
            {
                if (keep.Contains(c)) continue;

                TextBox tb = c as TextBox;
                if (tb != null)
                {
                    tb.ReadOnly = true;
                }
                else if (c is ComboBox || c is DateTimePicker)
                {
                    c.Enabled = false;
                }

                if (c.HasChildren) LockInputs(c, keep);
            }
        }

        // ---- Quick control builders (used by the forms) ----
        // Creates a TextBox with name, max length and standard font.
        public static TextBox Box(string name, int maxLength)
        {
            return new TextBox { Name = name, MaxLength = maxLength, Font = Theme.Body(10f) };
        }

        // Creates a ModernCombo with the given name.
        public static ComboBox Combo(string name)
        {
            return new ModernCombo { Name = name };
        }

        // Creates a short-format DateTimePicker with the given name.
        public static DateTimePicker Date(string name)
        {
            return new DateTimePicker { Name = name, Format = DateTimePickerFormat.Short, Font = Theme.Body(10f) };
        }

        // Creates an auto-size Label with the given name and text.
        public static Label Lbl(string name, string text)
        {
            return new Label { Name = name, Text = text, AutoSize = true, Font = Theme.Body(10f) };
        }

        // Creates a ModernButton; its style comes from the name (see ModernButton.KindFor).
        public static Button Btn(string name, string text, int width, int height)
        {
            return new ModernButton
            {
                Name = name,
                Text = text,
                Size = new Size(width, height),
                Kind = ModernButton.KindFor(name)
            };
        }

        /// <summary>Caption on top, control below. An optional "extra" control goes under the input.</summary>
        // ---- Layout builders ----
        // Builds one form field: caption label + input (wrapped for red error look) + optional extra control.
        public static Panel Field(string caption, Control c, int width, int height = 58, Control extra = null)
        {
            // host = what goes on the panel: InputBox for TextBox, ErrorFrame for DateTimePicker, else the control itself.
            Control host = c;
            TextBox tb = c as TextBox;
            DateTimePicker dtp = c as DateTimePicker;
            if (tb != null) host = new InputBox(tb);
            else if (dtp != null) host = new ErrorFrame(dtp);

            Panel p = new Panel { Margin = new Padding(0, 0, 10, 2) };

            // A caption ending with " *" means required: the star becomes a separate red label.
            bool required = caption.EndsWith(" *");
            if (required) caption = caption.Substring(0, caption.Length - 2);

            Label cap = new Label
            {
                Text = caption,
                AutoSize = true,
                Location = new Point(-2, 0),      // text lines up with the left edge of the input below
                Font = Theme.Body(9f),
                ForeColor = Theme.Muted,
                // Tag rules: "caption" = field caption label (themed as muted text).
                Tag = "caption"
            };

            host.Location = new Point(0, 20);
            host.Width = width - 4;

            p.Controls.Add(cap);
            if (required)
            {
                Label star = new Label
                {
                    Text = "*",
                    AutoSize = true,
                    ForeColor = Color.FromArgb(220, 38, 38),
                    Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                    // Tag rules: "keep" = keep this color/font as is (do not restyle).
                    Tag = "keep",
                    Location = new Point(cap.Left + cap.PreferredWidth - 2, -1)
                };
                p.Controls.Add(star);
            }
            p.Controls.Add(host);

            // Total height = caption + input + padding (+ extra control if given).
            int h = 20 + host.Height + 6;
            if (extra != null)
            {
                extra.Location = new Point(0, 20 + host.Height + 4);
                p.Controls.Add(extra);
                h = 20 + host.Height + 4 + Math.Max(extra.Height, 20) + 6;
            }
            p.Size = new Size(width, h);
            return p;
        }

        /// <summary>A row of buttons side by side.</summary>
        // Puts the given controls in one horizontal row (10px gap).
        public static FlowLayoutPanel Row(params Control[] items)
        {
            FlowLayoutPanel row = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Margin = new Padding(0, 6, 0, 0)
            };
            foreach (Control item in items)
            {
                item.Margin = new Padding(0, 0, 10, 0);
                row.Controls.Add(item);
            }
            return row;
        }

        /// <summary>Search bar: search-by list, keyword box, Search and Show All buttons.</summary>
        // Builds the top search bar; the buttons are positioned by fixed X coordinates.
        public static Panel SearchBar(ComboBox by, TextBox keyword, Button search, Button showAll)
        {
            Panel p = new Panel { Name = "pnlSearch", Dock = DockStyle.Top, Height = 56 };

            by.Location = new Point(0, 12);
            by.Width = 120;

            InputBox box = new InputBox(keyword);
            box.Location = new Point(130, 11);
            box.Width = 210;

            search.Location = new Point(350, 10);
            showAll.Location = new Point(450, 10);

            p.Controls.Add(by);
            p.Controls.Add(box);
            p.Controls.Add(search);
            p.Controls.Add(showAll);
            return p;
        }
    }
}