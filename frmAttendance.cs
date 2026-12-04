using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// ===== FILE: 23_frmAttendance.cs =====
// Attendance and Leave screen: daily attendance, monthly summary, leave requests, leave balances.
// Who can use: Admin and Staff (only the Admin sees Approve/Reject for leave).
// Touches: vw_Attendance, vw_AttendanceMonthly, vw_LeaveRequests, vw_LeaveBalance, Employees, LeaveTypes;
//          sp_Attendance_Save, sp_Attendance_Delete, sp_Attendance_MarkAllPresent, sp_Leave_File, sp_Leave_Decide, sp_Leave_Cancel.

namespace OtegoEMS
{
    // Create a BLANK Form named frmAttendance, then paste this whole file over it.
    // Admin and Staff can record attendance and file leave. Only the Admin approves or rejects leave.
    /// <summary>Attendance and Leave form (4 views switched by cmbView).</summary>
    public partial class frmAttendance : Form
    {
        // ---- Controls ----
        // ---------- common ----------
        private ComboBox cmbView;
        private Panel pnlDaily, pnlMonthly, pnlLeave, pnlBalance;
        private readonly FormCheck _check = new FormCheck();

        // ---------- daily attendance ----------
        private DateTimePicker dtpDate;
        private TextBox txtIn, txtOut;     // time in / time out: typed as text (e.g. 7:45 AM), empty = not set
        private ComboBox cmbEmp, cmbStatus;
        private TextBox txtRemarks;
        private Button btnSaveAtt, btnDeleteAtt, btnClearAtt, btnMarkAll;
        private DataGridView dgvAtt;
        private Label lblAttSummary;
        private int _selectedAttId;

        // ---------- monthly summary ----------
        private ComboBox cmbMonth, cmbYear;
        private Button btnLoadMonthly, btnPrintMonthly, btnExportMonthly;
        private DataGridView dgvMonthly;
        private Label lblMonthlyInfo;

        // ---------- leave requests ----------
        private ComboBox cmbLeaveEmp, cmbLeaveType, cmbLeaveFilter;
        private DateTimePicker dtpFrom, dtpTo;
        private TextBox txtReason;
        private Button btnFileLeave, btnApprove, btnReject, btnCancelLeave;
        private DataGridView dgvLeave;
        private Label lblLeaveInfo;

        // ---------- leave balances ----------
        private TextBox txtBalanceFind;
        private DataGridView dgvBalance;

        // ---- Colors (status text in the grids) ----
        private static readonly Color Amber = Color.FromArgb(146, 64, 14);
        private static readonly Color Green = Color.FromArgb(21, 128, 61);
        private static readonly Color Gray = Color.FromArgb(148, 163, 184);

        // Constructor. Called by: main menu / MDI shell when the user opens Attendance.
        // Calls: InitializeComponent, BuildUi. Load event runs frmAttendance_Load.
        public frmAttendance()
        {
            InitializeComponent();
            BuildUi();
            Load += frmAttendance_Load;
        }

        // =====================================================================
        //  UI
        // =====================================================================
        // Builds the top bar (view selector + hint) and the 4 pages. Called by: constructor.
        // Calls: BuildDailyPage, BuildMonthlyPage, BuildLeavePage, BuildBalancePage.
        private void BuildUi()
        {
            Text = "Attendance and Leave";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);

            cmbView = Ui.Combo("cmbView");
            cmbView.Width = 230;
            cmbView.Location = new Point(14, 18);
            Label hint = new Label
            {
                Text = "Work starts at 7:30 AM. Time in after 7:30 is saved as Late.",
                AutoSize = true,
                Location = new Point(262, 24),
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            CardPanel pnlTop = new CardPanel { Name = "pnlTop", Dock = DockStyle.Top, Height = 68 };
            pnlTop.Controls.Add(cmbView);
            pnlTop.Controls.Add(hint);

            Panel gapTop = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            Panel host = new Panel { Name = "pnlHost", Dock = DockStyle.Fill, Tag = "bg" };

            BuildDailyPage();
            BuildMonthlyPage();
            BuildLeavePage();
            BuildBalancePage();
            host.Controls.Add(pnlDaily);
            host.Controls.Add(pnlMonthly);
            host.Controls.Add(pnlLeave);
            host.Controls.Add(pnlBalance);

            Padding = new Padding(16);
            Controls.Add(host);
            Controls.Add(gapTop);
            Controls.Add(pnlTop);

            cmbView.SelectedIndexChanged += (s, e) => ShowView();
        }

        // Creates an empty docked label used as the summary line under each grid. Called by: Build*Page.
        private static Label MakeInfoLabel(DockStyle dock, int height)
        {
            return new Label
            {
                Dock = dock,
                Height = height,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
        }

        // Builds the Daily attendance page (form on top, grid below). Called by: BuildUi.
        // Buttons call Guard(SaveAttendance / DeleteAttendance / MarkAllPresent).
        // ---------------- daily attendance ----------------
        private void BuildDailyPage()
        {
            pnlDaily = new Panel { Name = "pnlDaily", Dock = DockStyle.Fill, Tag = "bg" };

            dtpDate = Ui.Date("dtpDate");     // future dates can be viewed (approved leave); saving them is blocked by the database
            cmbEmp = Ui.Combo("cmbEmp");
            cmbStatus = Ui.Combo("cmbStatus");
            // Time boxes are plain text boxes: type 7:45 AM (or 07:45 / 15:30). Leave empty if there is no time.
            txtIn = Ui.Box("txtIn", 12);
            txtOut = Ui.Box("txtOut", 12);
            txtRemarks = Ui.Box("txtRemarks", 100);

            btnSaveAtt = Ui.Btn("btnSaveAtt", "Save", 110, 36);
            btnDeleteAtt = Ui.Btn("btnDeleteAtt", "Delete", 110, 36);
            btnClearAtt = Ui.Btn("btnClearAtt", "Clear", 110, 36);
            btnMarkAll = Ui.Btn("btnMarkAll", "Mark all present", 170, 36);
            ((ModernButton)btnMarkAll).Kind = ButtonKind.Outline;

            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(14, 10, 14, 0) };
            flow.Controls.Add(Ui.Field("Date", dtpDate, 150));
            flow.Controls.Add(Ui.Field("Employee", cmbEmp, 320));
            flow.Controls.Add(Ui.Field("Status", cmbStatus, 160));
            flow.Controls.Add(Ui.Field("Time in (e.g. 7:45 AM)", txtIn, 170));
            flow.Controls.Add(Ui.Field("Time out (e.g. 5:00 PM)", txtOut, 170));
            Panel fRemarks = Ui.Field("Remarks", txtRemarks, 400);
            flow.Controls.Add(fRemarks);
            flow.SetFlowBreak(fRemarks, true);
            flow.Controls.Add(Ui.Row(btnSaveAtt, btnDeleteAtt, btnClearAtt, btnMarkAll));

            CardPanel formCard = new CardPanel { Name = "dailyForm", Dock = DockStyle.Top, Height = 214, Padding = new Padding(4) };
            formCard.Controls.Add(flow);

            dgvAtt = new DataGridView { Name = "dgvAtt", Dock = DockStyle.Fill };
            lblAttSummary = MakeInfoLabel(DockStyle.Bottom, 34);
            CardPanel gridCard = new CardPanel { Name = "dailyGrid", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvAtt);
            gridCard.Controls.Add(lblAttSummary);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlDaily.Controls.Add(gridCard);
            pnlDaily.Controls.Add(gap);
            pnlDaily.Controls.Add(formCard);

            dtpDate.ValueChanged += (s, e) => Guard(() => { ClearAttForm(false); LoadAttendance(); });
            btnSaveAtt.Click += (s, e) => Guard(SaveAttendance);
            btnDeleteAtt.Click += (s, e) => Guard(DeleteAttendance);
            btnClearAtt.Click += (s, e) => ClearAttForm(true);
            btnMarkAll.Click += (s, e) => Guard(MarkAllPresent);
            dgvAtt.CellClick += (s, e) => { if (e.RowIndex >= 0) Guard(FillAttForm); };
            dgvAtt.CellFormatting += dgvAtt_CellFormatting;
        }

        // Builds the Monthly summary page (month/year + Show, Print, Export). Called by: BuildUi.
        // Show button calls LoadMonthly.
        // ---------------- monthly summary ----------------
        private void BuildMonthlyPage()
        {
            pnlMonthly = new Panel { Name = "pnlMonthly", Dock = DockStyle.Fill, Tag = "bg", Visible = false };

            cmbMonth = Ui.Combo("cmbMonth");
            cmbYear = Ui.Combo("cmbYear");
            btnLoadMonthly = Ui.Btn("btnLoadMonthly", "Show summary", 150, 36);
            btnPrintMonthly = Ui.Btn("btnPrintMonthly", "Print / PDF", 130, 36);
            btnExportMonthly = Ui.Btn("btnExportMonthly", "Export CSV", 120, 36);

            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(14, 8, 14, 0) };
            flow.Controls.Add(Ui.Field("Month", cmbMonth, 160));
            flow.Controls.Add(Ui.Field("Year", cmbYear, 110));
            Panel b1 = new Panel { Size = new Size(160, 62), Margin = new Padding(0, 0, 10, 2) };
            btnLoadMonthly.Location = new Point(0, 20);
            b1.Controls.Add(btnLoadMonthly);
            Panel b2 = new Panel { Size = new Size(140, 62), Margin = new Padding(0, 0, 10, 2) };
            btnPrintMonthly.Location = new Point(0, 20);
            b2.Controls.Add(btnPrintMonthly);
            Panel b3 = new Panel { Size = new Size(130, 62), Margin = new Padding(0, 0, 10, 2) };
            btnExportMonthly.Location = new Point(0, 20);
            b3.Controls.Add(btnExportMonthly);
            flow.Controls.Add(b1);
            flow.Controls.Add(b2);
            flow.Controls.Add(b3);

            CardPanel optionsCard = new CardPanel { Name = "monthlyOptions", Dock = DockStyle.Top, Height = 84, Padding = new Padding(4) };
            optionsCard.Controls.Add(flow);

            dgvMonthly = new DataGridView { Name = "dgvMonthly", Dock = DockStyle.Fill };
            lblMonthlyInfo = MakeInfoLabel(DockStyle.Bottom, 34);
            CardPanel gridCard = new CardPanel { Name = "monthlyGrid", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvMonthly);
            gridCard.Controls.Add(lblMonthlyInfo);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlMonthly.Controls.Add(gridCard);
            pnlMonthly.Controls.Add(gap);
            pnlMonthly.Controls.Add(optionsCard);

            btnLoadMonthly.Click += (s, e) => Guard(LoadMonthly);
            btnPrintMonthly.Click += (s, e) => Guard(() => GridTools.ShowPrintChoice(btnPrintMonthly,
                () => GridTools.PrintPreview(dgvMonthly, MonthlyTitle()),
                () => GridTools.SavePdf(dgvMonthly, MonthlyTitle())));
            btnExportMonthly.Click += (s, e) => Guard(() => GridTools.ExportCsv(dgvMonthly, MonthlyTitle().Replace(' ', '_')));
        }

        // Builds the Leave requests page (filing form + grid with status filter). Called by: BuildUi.
        // Buttons call FileLeave / DecideLeave / CancelLeave; filter calls LoadLeave.
        // ---------------- leave requests ----------------
        private void BuildLeavePage()
        {
            pnlLeave = new Panel { Name = "pnlLeave", Dock = DockStyle.Fill, Tag = "bg", Visible = false };

            cmbLeaveEmp = Ui.Combo("cmbLeaveEmp");
            cmbLeaveType = Ui.Combo("cmbLeaveType");
            dtpFrom = Ui.Date("dtpFrom");
            dtpTo = Ui.Date("dtpTo");
            txtReason = Ui.Box("txtReason", 150);

            btnFileLeave = Ui.Btn("btnFileLeave", "File leave", 130, 36);
            btnApprove = Ui.Btn("btnApprove", "Approve", 120, 36);
            btnReject = Ui.Btn("btnReject", "Reject", 110, 36);
            ((ModernButton)btnReject).Kind = ButtonKind.Danger;
            btnCancelLeave = Ui.Btn("btnCancelLeave", "Cancel request", 150, 36);

            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(14, 10, 14, 0) };
            flow.Controls.Add(Ui.Field("Employee", cmbLeaveEmp, 320));
            flow.Controls.Add(Ui.Field("Leave type", cmbLeaveType, 170));
            flow.Controls.Add(Ui.Field("From", dtpFrom, 150));
            Panel fTo = Ui.Field("To", dtpTo, 150);
            flow.Controls.Add(fTo);
            flow.SetFlowBreak(fTo, true);
            Panel fReason = Ui.Field("Reason (optional)", txtReason, 490);
            flow.Controls.Add(fReason);
            flow.SetFlowBreak(fReason, true);
            flow.Controls.Add(Ui.Row(btnFileLeave, btnApprove, btnReject, btnCancelLeave));

            CardPanel formCard = new CardPanel { Name = "leaveForm", Dock = DockStyle.Top, Height = 214, Padding = new Padding(4) };
            formCard.Controls.Add(flow);

            dgvLeave = new DataGridView { Name = "dgvLeave", Dock = DockStyle.Fill };
            lblLeaveInfo = MakeInfoLabel(DockStyle.Bottom, 34);

            cmbLeaveFilter = Ui.Combo("cmbLeaveFilter");
            cmbLeaveFilter.Width = 170;
            cmbLeaveFilter.Location = new Point(60, 12);
            Label capShow = new Label
            {
                Text = "Show",
                AutoSize = false,
                Size = new Size(54, 34),
                Location = new Point(0, 12),
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            Panel filterBar = new Panel { Dock = DockStyle.Top, Height = 56 };
            filterBar.Controls.Add(capShow);
            filterBar.Controls.Add(cmbLeaveFilter);

            CardPanel gridCard = new CardPanel { Name = "leaveGrid", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvLeave);
            gridCard.Controls.Add(lblLeaveInfo);
            gridCard.Controls.Add(filterBar);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlLeave.Controls.Add(gridCard);
            pnlLeave.Controls.Add(gap);
            pnlLeave.Controls.Add(formCard);

            btnFileLeave.Click += (s, e) => Guard(FileLeave);
            btnApprove.Click += (s, e) => Guard(() => DecideLeave("Approved"));
            btnReject.Click += (s, e) => Guard(() => DecideLeave("Rejected"));
            btnCancelLeave.Click += (s, e) => Guard(CancelLeave);
            cmbLeaveFilter.SelectedIndexChanged += (s, e) => Guard(LoadLeave);
            dgvLeave.CellFormatting += dgvLeave_CellFormatting;
        }

        // Builds the Leave balances page (search box + grid). Called by: BuildUi.
        // Search box calls ApplyBalanceFilter.
        // ---------------- leave balances ----------------
        private void BuildBalancePage()
        {
            pnlBalance = new Panel { Name = "pnlBalance", Dock = DockStyle.Fill, Tag = "bg", Visible = false };

            txtBalanceFind = Ui.Box("txtBalanceFind", 100);
            InputBox findBox = new InputBox(txtBalanceFind);
            findBox.Location = new Point(76, 11);
            findBox.Width = 260;
            Label cap = new Label
            {
                Text = "Employee",
                AutoSize = false,
                Size = new Size(72, 34),
                Location = new Point(0, 11),
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            Label note = new Label
            {
                Text = "Leave credits for " + DateTime.Today.Year + " (pending requests are already deducted).",
                AutoSize = false,
                Location = new Point(352, 11),
                Size = new Size(520, 34),
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            Panel bar = new Panel { Dock = DockStyle.Top, Height = 56 };
            bar.Controls.Add(cap);
            bar.Controls.Add(findBox);
            bar.Controls.Add(note);

            dgvBalance = new DataGridView { Name = "dgvBalance", Dock = DockStyle.Fill };
            CardPanel card = new CardPanel { Name = "balanceCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            card.Controls.Add(dgvBalance);
            card.Controls.Add(bar);
            pnlBalance.Controls.Add(card);

            txtBalanceFind.TextChanged += (s, e) => ApplyBalanceFilter();
        }

        // =====================================================================
        //  LOAD
        // =====================================================================
        // Form Load: applies theme, hides Approve/Reject for non-Admin, fills combo items, then opens the first view.
        // Called by: Load event (hooked in constructor).
        private void frmAttendance_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);
                StrongSelection(dgvAtt);
                StrongSelection(dgvLeave);

                // Only the Admin decides on leave requests
                btnApprove.Visible = Session.IsAdmin;
                btnReject.Visible = Session.IsAdmin;

                cmbView.Items.AddRange(new object[] { "Daily attendance", "Monthly summary", "Leave requests", "Leave balances" });

                cmbStatus.Items.AddRange(new object[] { "Present", "Late", "Half-day", "Absent", "On leave" });

                cmbMonth.Items.AddRange(CultureInfo.InvariantCulture.DateTimeFormat.MonthNames.Take(12).ToArray());
                int year = DateTime.Today.Year;
                for (int y = year - 2; y <= year; y++) cmbYear.Items.Add(y.ToString());
                cmbMonth.SelectedIndex = DateTime.Today.Month - 1;
                cmbYear.SelectedItem = year.ToString();

                cmbLeaveFilter.Items.AddRange(new object[] { "All", "Pending", "Approved", "Rejected", "Cancelled" });
                cmbLeaveFilter.SelectedIndex = 0;

                LoadLookups();
                cmbView.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Fills the employee combos (active employees only) and leave types from the database.
        // Called by: frmAttendance_Load. Reads: Employees, LeaveTypes.
        private void LoadLookups()
        {
            List<ComboItem> a = DatabaseHelper.GetComboItems(
                "SELECT EmpID, FullName FROM dbo.Employees WHERE IsActive = 1 ORDER BY FullName");
            cmbEmp.DataSource = null;
            cmbEmp.DisplayMember = "Text";
            cmbEmp.ValueMember = "Value";
            cmbEmp.DataSource = a;
            cmbEmp.SelectedIndex = -1;

            // a separate list for the leave form (two combo boxes must not share one list)
            List<ComboItem> b = DatabaseHelper.GetComboItems(
                "SELECT EmpID, FullName FROM dbo.Employees WHERE IsActive = 1 ORDER BY FullName");
            cmbLeaveEmp.DataSource = null;
            cmbLeaveEmp.DisplayMember = "Text";
            cmbLeaveEmp.ValueMember = "Value";
            cmbLeaveEmp.DataSource = b;
            cmbLeaveEmp.SelectedIndex = -1;

            cmbLeaveType.Items.Clear();
            DataTable types = DatabaseHelper.GetTable("SELECT TypeName FROM dbo.LeaveTypes ORDER BY TypeName");
            foreach (DataRow r in types.Rows) cmbLeaveType.Items.Add(r["TypeName"].ToString());
        }

        // Shows only the page chosen in cmbView and loads its data. Called by: cmbView.SelectedIndexChanged.
        // Calls: LoadAttendance / LoadMonthly / LoadLeave / LoadBalances.
        private void ShowView()
        {
            int i = cmbView.SelectedIndex;
            pnlDaily.Visible = i == 0;
            pnlMonthly.Visible = i == 1;
            pnlLeave.Visible = i == 2;
            pnlBalance.Visible = i == 3;

            if (i == 0) Guard(LoadAttendance);
            else if (i == 1) Guard(LoadMonthly);
            else if (i == 2) Guard(LoadLeave);
            else if (i == 3) Guard(LoadBalances);
        }

        // Runs an action and shows any error in a message box (no crash). Called by: button and event handlers.
        private void Guard(Action a)
        {
            try { a(); }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        // Makes the selected grid row clearly visible (light blue). Called by: frmAttendance_Load.
        private static void StrongSelection(DataGridView g)
        {
            Color back = Color.FromArgb(191, 219, 254);
            g.DefaultCellStyle.SelectionBackColor = back;
            g.DefaultCellStyle.SelectionForeColor = Theme.Navy;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = back;
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Theme.Navy;
        }

        // =====================================================================
        //  DAILY ATTENDANCE
        // =====================================================================
        // Loads attendance of the chosen date into dgvAtt and updates the summary line.
        // Called by: ShowView, dtpDate change, Save/Delete/MarkAll. Reads: vw_Attendance.
        private void LoadAttendance()
        {
            DateTime day = dtpDate.Value.Date;
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT AttID, WorkDate, EmpID, FullName, DeptName, Status, TimeIn, TimeOut, LateMinutes, Remarks, RecordedBy " +
                "FROM dbo.vw_Attendance WHERE WorkDate = @d ORDER BY FullName",
                new Dictionary<string, object> { { "@d", day } });

            dgvAtt.DataSource = dt;
            dgvAtt.Columns["AttID"].Visible = false;
            dgvAtt.Columns["WorkDate"].Visible = false;
            dgvAtt.Columns["EmpID"].HeaderText = "Employee ID";
            dgvAtt.Columns["FullName"].HeaderText = "Name";
            dgvAtt.Columns["DeptName"].HeaderText = "Department";
            dgvAtt.Columns["TimeIn"].HeaderText = "Time in";
            dgvAtt.Columns["TimeOut"].HeaderText = "Time out";
            dgvAtt.Columns["LateMinutes"].HeaderText = "Late by";
            dgvAtt.Columns["RecordedBy"].HeaderText = "Recorded by";
            Theme.FitColumns(dgvAtt);
            dgvAtt.ClearSelection();

            int expected = Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM dbo.Employees WHERE IsActive = 1 AND DateHired <= @d",
                new Dictionary<string, object> { { "@d", day } }));

            Func<string, int> count = s => dt.AsEnumerable().Count(r => r.Field<string>("Status") == s);
            lblAttSummary.Text = "Recorded: " + dt.Rows.Count + " of " + expected +
                                 "    |    Present: " + count("Present") +
                                 "    |    Late: " + count("Late") +
                                 "    |    Half-day: " + count("Half-day") +
                                 "    |    Absent: " + count("Absent") +
                                 "    |    On leave: " + count("On leave");
        }

        // Grid cell formatting: shows late minutes as hrs/mins and colors the Status text.
        // Called by: dgvAtt.CellFormatting.
        private void dgvAtt_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            // Late minutes shown as hours and minutes (482 -> 8 hrs 2 mins)
            if (dgvAtt.Columns[e.ColumnIndex].Name == "LateMinutes")
            {
                int mins;
                if (e.Value != null && e.Value != DBNull.Value && int.TryParse(Convert.ToString(e.Value), out mins))
                {
                    if (mins <= 0) e.Value = "-";
                    else if (mins < 60) e.Value = mins + " mins";
                    else e.Value = (mins / 60) + " hr" + (mins / 60 > 1 ? "s" : "") +
                                   (mins % 60 > 0 ? " " + (mins % 60) + " mins" : "");
                    e.FormattingApplied = true;
                }
                return;
            }

            if (dgvAtt.Columns[e.ColumnIndex].Name != "Status") return;
            string s = Convert.ToString(e.Value);
            if (s == "Late" || s == "Half-day") e.CellStyle.ForeColor = Amber;
            else if (s == "Absent") e.CellStyle.ForeColor = Theme.Danger;
            else if (s == "On leave") e.CellStyle.ForeColor = Theme.Primary;
        }

        // Copies the clicked grid row into the form for editing. Called by: dgvAtt.CellClick.
        private void FillAttForm()
        {
            DataGridViewRow gr = dgvAtt.CurrentRow;
            DataRowView v = gr == null ? null : gr.DataBoundItem as DataRowView;
            if (v == null) return;

            _selectedAttId = Convert.ToInt32(v.Row["AttID"]);
            cmbEmp.SelectedValue = Convert.ToString(v.Row["EmpID"]);
            cmbStatus.SelectedItem = Convert.ToString(v.Row["Status"]);
            SetTime(txtIn, v.Row["TimeIn"]);
            SetTime(txtOut, v.Row["TimeOut"]);
            txtRemarks.Text = v.Row["Remarks"] == DBNull.Value ? "" : Convert.ToString(v.Row["Remarks"]);
            _check.Reset();
        }

        // Shows a database time value in a time box as "7:45 AM"; empty box when there is no time. Called by: FillAttForm.
        private static void SetTime(TextBox box, object value)
        {
            TimeSpan ts;
            if (value != null && value != DBNull.Value && TimeSpan.TryParse(Convert.ToString(value), out ts))
                box.Text = DateTime.Today.Add(ts).ToString("h:mm tt", CultureInfo.InvariantCulture);
            else
                box.Clear();
        }

        // Accepted typed formats for the time boxes (12-hour with AM/PM, or 24-hour).
        private static readonly string[] TimeFormats =
            { "h:mm tt", "hh:mm tt", "h:mmtt", "hh:mmtt", "h tt", "htt", "H:mm", "HH:mm" };

        // Reads a typed time such as "7:45 AM", "07:45" or "15:30".
        // Empty text = no time (returns true with time = null). Returns false when the text is not a valid time.
        // Called by: SaveAttendance.
        private static bool TryReadTime(string text, out TimeSpan? time)
        {
            time = null;
            text = (text ?? "").Trim();
            if (text.Length == 0) return true;

            DateTime parsed;
            if (DateTime.TryParseExact(text.ToUpperInvariant(), TimeFormats, CultureInfo.InvariantCulture,
                                       DateTimeStyles.None, out parsed))
            {
                time = parsed.TimeOfDay;
                return true;
            }
            return false;
        }

        // Clears the daily form. clearSelection = also remove the grid selection. Called by: Clear button, dtpDate change, Save/Delete.
        private void ClearAttForm(bool clearSelection)
        {
            _selectedAttId = 0;
            cmbEmp.SelectedIndex = -1;
            cmbStatus.SelectedIndex = -1;
            txtIn.Clear();
            txtOut.Clear();
            txtRemarks.Clear();
            _check.Reset();
            if (clearSelection) dgvAtt.ClearSelection();
        }

        // Validates then saves (insert or update) the attendance record. Called by: btnSaveAtt.
        // Calls: sp_Attendance_Save. The database sets Late by the 7:30 start time and blocks future dates.
        private void SaveAttendance()
        {
            Session.RequireLogin();

            // Validation: collect all errors first, then show them together.
            _check.Reset();
            _check.Fail(cmbEmp, cmbEmp.SelectedIndex < 0, "Please select an employee.");
            _check.Fail(cmbStatus, cmbStatus.SelectedIndex < 0, "Please select a status.");
            TimeSpan? timeIn, timeOut;
            bool inOk = TryReadTime(txtIn.Text, out timeIn);
            bool outOk = TryReadTime(txtOut.Text, out timeOut);
            _check.Fail(txtIn, !inOk, "Time in is not valid. Example: 7:45 AM");
            _check.Fail(txtOut, !outOk, "Time out is not valid. Example: 5:00 PM");
            if (cmbStatus.Text == "Late")
                _check.Fail(txtIn, inOk && !timeIn.HasValue, "Time in is required for a late record.");
            if (timeIn.HasValue && timeOut.HasValue)
                _check.Fail(txtOut, timeOut.Value <= timeIn.Value, "Time out must be later than time in.");
            _check.Throw();

            // SAVE: send the record to the stored procedure (empty time/remarks become NULL).
            string remarks = txtRemarks.Text.Trim();
            DatabaseHelper.ExecuteNonQuery("dbo.sp_Attendance_Save", new Dictionary<string, object>
            {
                { "@EmpID", ((ComboItem)cmbEmp.SelectedItem).Value },
                { "@WorkDate", dtpDate.Value.Date },
                { "@Status", cmbStatus.Text },
                { "@TimeIn", timeIn.HasValue ? (object)timeIn.Value : null },
                { "@TimeOut", timeOut.HasValue ? (object)timeOut.Value : null },
                { "@Remarks", remarks.Length == 0 ? null : remarks }
            }, CommandType.StoredProcedure);

            ClearAttForm(false);
            LoadAttendance();
        }

        // Deletes the selected attendance record after confirmation. Called by: btnDeleteAtt.
        // Calls: sp_Attendance_Delete.
        private void DeleteAttendance()
        {
            Session.RequireLogin();
            if (_selectedAttId == 0)
                throw new InvalidUserInputException("Select a record in the table first.");
            if (!UiMessage.Confirm("Delete the selected attendance record?")) return;

            DatabaseHelper.ExecuteNonQuery("dbo.sp_Attendance_Delete",
                new Dictionary<string, object> { { "@AttID", _selectedAttId } }, CommandType.StoredProcedure);
            ClearAttForm(false);
            LoadAttendance();
        }

        // Marks all employees without a record on the chosen date as Present. Called by: btnMarkAll.
        // Calls: sp_Attendance_MarkAllPresent (returns how many were added).
        private void MarkAllPresent()
        {
            Session.RequireLogin();
            string day = dtpDate.Value.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
            if (!UiMessage.Confirm("Mark every employee without a record on " + day + " as Present?")) return;

            object added = DatabaseHelper.ExecuteScalar("dbo.sp_Attendance_MarkAllPresent",
                new Dictionary<string, object> { { "@WorkDate", dtpDate.Value.Date } }, CommandType.StoredProcedure);
            LoadAttendance();
            UiMessage.Info(Convert.ToInt32(added) + " employee(s) marked present. Now edit the late or absent ones.");
        }

        // =====================================================================
        //  MONTHLY SUMMARY
        // =====================================================================
        // Title text used for print / PDF / CSV export. Called by: btnPrintMonthly, btnExportMonthly.
        private string MonthlyTitle()
        {
            return "Attendance Summary - " + cmbMonth.Text + " " + cmbYear.Text;
        }

        // Loads the per-employee totals of the chosen month/year into dgvMonthly.
        // Called by: ShowView, btnLoadMonthly. Reads: vw_AttendanceMonthly.
        private void LoadMonthly()
        {
            if (cmbMonth.SelectedIndex < 0 || cmbYear.SelectedIndex < 0)
                throw new InvalidUserInputException("Please choose the month and year.");

            DataTable dt = DatabaseHelper.GetTable(
                "SELECT EmpID, FullName, DeptName, DaysPresent, DaysLate, LateMinutes, HalfDays, DaysAbsent, DaysOnLeave " +
                "FROM dbo.vw_AttendanceMonthly WHERE Yr = @y AND Mo = @m ORDER BY FullName",
                new Dictionary<string, object>
                {
                    { "@y", int.Parse(cmbYear.Text, CultureInfo.InvariantCulture) },
                    { "@m", cmbMonth.SelectedIndex + 1 }
                });

            dgvMonthly.DataSource = dt;
            dgvMonthly.Columns["EmpID"].HeaderText = "Employee ID";
            dgvMonthly.Columns["FullName"].HeaderText = "Name";
            dgvMonthly.Columns["DeptName"].HeaderText = "Department";
            dgvMonthly.Columns["DaysPresent"].HeaderText = "Days present";
            dgvMonthly.Columns["DaysLate"].HeaderText = "Times late";
            dgvMonthly.Columns["LateMinutes"].HeaderText = "Late (min)";
            dgvMonthly.Columns["HalfDays"].HeaderText = "Half-days";
            dgvMonthly.Columns["DaysAbsent"].HeaderText = "Absent";
            dgvMonthly.Columns["DaysOnLeave"].HeaderText = "On leave";
            Theme.FitColumns(dgvMonthly);
            dgvMonthly.ClearSelection();

            lblMonthlyInfo.Text = dt.Rows.Count == 0
                ? "No attendance was recorded for " + cmbMonth.Text + " " + cmbYear.Text + "."
                : "Employees: " + dt.Rows.Count;
        }

        // =====================================================================
        //  LEAVE REQUESTS
        // =====================================================================
        // Loads leave requests into dgvLeave, filtered by status when not "All".
        // Called by: ShowView, cmbLeaveFilter, FileLeave/DecideLeave/CancelLeave. Reads: vw_LeaveRequests.
        private void LoadLeave()
        {
            string sql = "SELECT LeaveID, EmpID, FullName, LeaveType, StartDate, EndDate, Days, Reason, Status, RequestedBy, DecidedBy " +
                         "FROM dbo.vw_LeaveRequests ";
            Dictionary<string, object> p = null;
            if (cmbLeaveFilter.SelectedIndex > 0)
            {
                sql += "WHERE Status = @s ";
                p = new Dictionary<string, object> { { "@s", cmbLeaveFilter.Text } };
            }
            sql += "ORDER BY RequestedOn DESC, LeaveID DESC";

            DataTable dt = DatabaseHelper.GetTable(sql, p);
            dgvLeave.DataSource = dt;
            dgvLeave.Columns["LeaveID"].Visible = false;
            dgvLeave.Columns["EmpID"].HeaderText = "Employee ID";
            dgvLeave.Columns["FullName"].HeaderText = "Name";
            dgvLeave.Columns["LeaveType"].HeaderText = "Type";
            dgvLeave.Columns["StartDate"].HeaderText = "From";
            dgvLeave.Columns["EndDate"].HeaderText = "To";
            dgvLeave.Columns["StartDate"].DefaultCellStyle.Format = "MMM dd, yyyy";
            dgvLeave.Columns["EndDate"].DefaultCellStyle.Format = "MMM dd, yyyy";
            dgvLeave.Columns["RequestedBy"].HeaderText = "Filed by";
            dgvLeave.Columns["DecidedBy"].HeaderText = "Decided by";
            Theme.FitColumns(dgvLeave);
            dgvLeave.ClearSelection();

            int pending = dt.AsEnumerable().Count(r => r.Field<string>("Status") == "Pending");
            lblLeaveInfo.Text = "Requests: " + dt.Rows.Count + "    |    Pending: " + pending +
                                (Session.IsAdmin ? "" : "    |    Only the Admin can approve or reject.");
        }

        // Colors the leave Status text (Pending amber, Approved green, others gray). Called by: dgvLeave.CellFormatting.
        private void dgvLeave_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || dgvLeave.Columns[e.ColumnIndex].Name != "Status") return;
            string s = Convert.ToString(e.Value);
            if (s == "Pending") e.CellStyle.ForeColor = Amber;
            else if (s == "Approved") e.CellStyle.ForeColor = Green;
            else e.CellStyle.ForeColor = Gray;
        }

        // Returns the LeaveID and status of the selected leave row; throws if none is selected.
        // Called by: DecideLeave, CancelLeave.
        private int SelectedLeaveId(out string status)
        {
            status = "";
            DataGridViewRow gr = dgvLeave.CurrentRow;
            if (gr == null || !gr.Selected)
                throw new InvalidUserInputException("Select a leave request in the table first.");
            status = Convert.ToString(gr.Cells["Status"].Value);
            return Convert.ToInt32(gr.Cells["LeaveID"].Value);
        }

        // Validates and files a new leave request (status starts as Pending). Called by: btnFileLeave.
        // Calls: sp_Leave_File (the database counts the leave days, Sundays excluded, and checks the balance).
        private void FileLeave()
        {
            Session.RequireLogin();

            _check.Reset();
            _check.Fail(cmbLeaveEmp, cmbLeaveEmp.SelectedIndex < 0, "Please select an employee.");
            _check.Fail(cmbLeaveType, cmbLeaveType.SelectedIndex < 0, "Please select a leave type.");
            _check.Fail(dtpTo, dtpTo.Value.Date < dtpFrom.Value.Date, "The end date cannot be before the start date.");
            _check.Throw();

            string reason = txtReason.Text.Trim();
            DatabaseHelper.ExecuteNonQuery("dbo.sp_Leave_File", new Dictionary<string, object>
            {
                { "@EmpID", ((ComboItem)cmbLeaveEmp.SelectedItem).Value },
                { "@LeaveType", cmbLeaveType.Text },
                { "@StartDate", dtpFrom.Value.Date },
                { "@EndDate", dtpTo.Value.Date },
                { "@Reason", reason.Length == 0 ? null : reason }
            }, CommandType.StoredProcedure);

            cmbLeaveEmp.SelectedIndex = -1;
            cmbLeaveType.SelectedIndex = -1;
            txtReason.Clear();
            _check.Reset();
            LoadLeave();
            UiMessage.Info("Leave request filed. It is now waiting for the Admin's approval.");
        }

        // Admin only: approves or rejects the selected pending request. Called by: btnApprove, btnReject.
        // Calls: sp_Leave_Decide.
        private void DecideLeave(string decision)
        {
            if (!Session.IsAdmin)
                throw new InvalidUserInputException("Only an Admin can approve or reject leave requests.");

            string status;
            int id = SelectedLeaveId(out status);
            if (status != "Pending")
                throw new InvalidUserInputException("Only a pending request can be approved or rejected.");

            string who = Convert.ToString(dgvLeave.CurrentRow.Cells["FullName"].Value);
            if (!UiMessage.Confirm((decision == "Approved" ? "Approve" : "Reject") + " the leave of " + who + "?")) return;

            DatabaseHelper.ExecuteNonQuery("dbo.sp_Leave_Decide",
                new Dictionary<string, object> { { "@LeaveID", id }, { "@Decision", decision } }, CommandType.StoredProcedure);
            LoadLeave();
        }

        // Cancels the selected pending or approved request. Called by: btnCancelLeave.
        // Calls: sp_Leave_Cancel.
        private void CancelLeave()
        {
            Session.RequireLogin();
            string status;
            int id = SelectedLeaveId(out status);
            if (status != "Pending" && status != "Approved")
                throw new InvalidUserInputException("Only a pending or approved request can be cancelled.");

            if (!UiMessage.Confirm("Cancel the selected leave request?")) return;

            DatabaseHelper.ExecuteNonQuery("dbo.sp_Leave_Cancel",
                new Dictionary<string, object> { { "@LeaveID", id } }, CommandType.StoredProcedure);
            LoadLeave();
        }

        // =====================================================================
        //  LEAVE BALANCES
        // =====================================================================
        // Loads leave credits per employee and leave type. Called by: ShowView. Reads: vw_LeaveBalance.
        private void LoadBalances()
        {
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT EmpID, FullName, LeaveType, Allowed, Used, Pending, Remaining " +
                "FROM dbo.vw_LeaveBalance ORDER BY FullName, LeaveType");
            dgvBalance.DataSource = dt;
            dgvBalance.Columns["EmpID"].HeaderText = "Employee ID";
            dgvBalance.Columns["FullName"].HeaderText = "Name";
            dgvBalance.Columns["LeaveType"].HeaderText = "Leave type";
            dgvBalance.Columns["Allowed"].HeaderText = "Credits";
            Theme.FitColumns(dgvBalance);
            dgvBalance.ClearSelection();
            ApplyBalanceFilter();
        }

        // Filters dgvBalance by name or Employee ID typed in txtBalanceFind. Called by: txtBalanceFind.TextChanged, LoadBalances.
        // Quotes and wildcard characters are removed so the RowFilter text stays safe.
        private void ApplyBalanceFilter()
        {
            DataTable dt = dgvBalance.DataSource as DataTable;
            if (dt == null) return;

            string key = txtBalanceFind.Text.Trim();
            if (key.Length == 0)
            {
                dt.DefaultView.RowFilter = "";
                return;
            }
            key = key.Replace("'", "''").Replace("[", "").Replace("]", "").Replace("*", "").Replace("%", "");
            dt.DefaultView.RowFilter = "FullName LIKE '%" + key + "%' OR EmpID LIKE '%" + key + "%'";
        }
    }
}