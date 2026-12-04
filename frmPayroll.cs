using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace OtegoEMS
{
    // Create a BLANK Form named frmPayroll, then paste this whole file over it.
    // Admin only. Pay periods: 1st-15th and 16th-end of the month. Basic pay = monthly salary / 2.
    /// <summary>Payroll form: two pages in one form (Prepare payroll / Payroll history), switched by cmbView.</summary>
    public partial class frmPayroll : Form
    {
        // ---- Controls ----
        private ComboBox cmbView, cmbMonth, cmbYear, cmbCutoff;
        private Button btnLoad, btnProcess;
        private DataGridView dgvDraft, dgvRuns, dgvItems;
        private Label lblDraftInfo, lblDraftTotal, lblItemsInfo, lblItemsTotal;
        private Panel pnlPrepare, pnlHistory;
        private TextBox txtFind;
        private Label lblSelected;
        private Button btnFind, btnShowAll, btnVoid, btnPrintRegister, btnExportItems, btnPrintAllSlips, btnPrintSlip;
        private CheckBox chkHideVoided;
        private CheckBox chkAutoDeduct;    // "Fill deductions from attendance" (Prepare page)

        // ---- Data / state flags ----
        private DataTable _draft;          // employees being prepared (editable)
        private DataTable _items;          // payslips shown in the history grid
        // _binding = true while grids are being filled in code, so SelectionChanged events are ignored.
        private bool _binding;
        // _findMode = history grid shows search results (all periods) instead of one run.
        private bool _findMode;
        // _updatingNet = guards Draft_ColumnChanged so setting NetPay does not trigger itself again.
        private bool _updatingNet;

        // ---- Attendance deduction rules (change these two numbers if the company rules change) ----
        // Daily rate = monthly salary / WorkDaysPerMonth (Mon-Sat = 26 days, same as the leave day count).
        // Late rate per minute = daily rate / HoursPerDay / 60.
        private const decimal WorkDaysPerMonth = 26m;
        private const decimal HoursPerDay = 8m;

        // ---- Colors ----
        private static readonly Color EditBack = Color.FromArgb(255, 251, 235);   // light amber = editable cell
        private static readonly Color MutedGray = Color.FromArgb(148, 163, 184);

        // Constructor: builds the controls in code (BuildUi), then loads data in frmPayroll_Load.
        public frmPayroll()
        {
            InitializeComponent();
            BuildUi();
            Load += frmPayroll_Load;
        }

        // =====================================================================
        //  BUILD UI
        // =====================================================================
        private void BuildUi()
        {
            Text = "Payroll";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);

            // ---- top card: choose the view
            cmbView = Ui.Combo("cmbView");
            cmbView.Width = 230;
            cmbView.Location = new Point(14, 18);
            Label lblHint = new Label
            {
                Text = "Payroll is visible to the Admin only.",
                AutoSize = true,
                Location = new Point(262, 24),
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            CardPanel pnlTop = new CardPanel { Name = "pnlTop", Dock = DockStyle.Top, Height = 68 };
            pnlTop.Controls.Add(cmbView);
            pnlTop.Controls.Add(lblHint);

            Panel gapTop = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };

            Panel host = new Panel { Name = "pnlHost", Dock = DockStyle.Fill, Tag = "bg" };
            BuildPreparePage();
            BuildHistoryPage();
            host.Controls.Add(pnlPrepare);
            host.Controls.Add(pnlHistory);

            Padding = new Padding(16);    // page margin around the cards
            Controls.Add(host);
            Controls.Add(gapTop);
            Controls.Add(pnlTop);

            cmbView.SelectedIndexChanged += (s, e) => ShowView();
        }

        // =====================================================================
        //  PREPARE PAGE (BUILD UI)
        // =====================================================================

        // Builds the Prepare page (period pickers, editable draft grid, Process button).
        // Called by: BuildUi.
        private void BuildPreparePage()
        {
            // Dock order trick: controls added first sit at the back; Fill is added first, then Top/Bottom bars.
            pnlPrepare = new Panel { Name = "pnlPrepare", Dock = DockStyle.Fill, Tag = "bg" };

            cmbMonth = Ui.Combo("cmbMonth");
            cmbYear = Ui.Combo("cmbYear");
            cmbCutoff = Ui.Combo("cmbCutoff");
            btnLoad = Ui.Btn("btnLoad", "Load employees", 150, 36);

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                Padding = new Padding(14, 8, 14, 0)
            };
            flow.Controls.Add(Ui.Field("Month", cmbMonth, 160));
            flow.Controls.Add(Ui.Field("Year", cmbYear, 110));
            flow.Controls.Add(Ui.Field("Cut-off", cmbCutoff, 210));
            Panel loadHost = new Panel { Size = new Size(160, 62), Margin = new Padding(0, 0, 10, 2) };
            btnLoad.Location = new Point(0, 20);
            loadHost.Controls.Add(btnLoad);
            flow.Controls.Add(loadHost);

            // When ticked, Load employees fills Deductions + reason from the Attendance records of the period
            chkAutoDeduct = new CheckBox
            {
                Name = "chkAutoDeduct",
                Text = "Fill deductions from attendance",
                Checked = true,
                AutoSize = true,
                Font = Theme.Body(10f),
                Location = new Point(0, 28)
            };
            Panel autoHost = new Panel { Size = new Size(290, 62), Margin = new Padding(6, 0, 0, 2) };
            autoHost.Controls.Add(chkAutoDeduct);
            flow.Controls.Add(autoHost);

            CardPanel optionsCard = new CardPanel { Name = "optionsCard", Dock = DockStyle.Top, Height = 84, Padding = new Padding(4) };
            optionsCard.Controls.Add(flow);

            // grid card
            dgvDraft = new DataGridView { Name = "dgvDraft", Dock = DockStyle.Fill };

            lblDraftInfo = new Label
            {
                Name = "lblDraftInfo",
                Dock = DockStyle.Top,
                Height = 30,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = "Choose the pay period, then click Load employees."
            };

            lblDraftTotal = new Label
            {
                Name = "lblDraftTotal",
                Dock = DockStyle.Fill,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Text = ""
            };
            btnProcess = Ui.Btn("btnProcess", "Process payroll", 190, 36);
            btnProcess.Dock = DockStyle.Right;
            btnProcess.Enabled = false;
            Panel bottom = new Panel { Name = "pnlDraftBottom", Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(0, 10, 0, 4) };
            // Fill label added first, then the Right-docked button, so the label takes the leftover space.
            bottom.Controls.Add(lblDraftTotal);     // Fill first, then Right
            bottom.Controls.Add(btnProcess);

            CardPanel gridCard = new CardPanel { Name = "draftCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvDraft);
            gridCard.Controls.Add(bottom);
            gridCard.Controls.Add(lblDraftInfo);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlPrepare.Controls.Add(gridCard);
            pnlPrepare.Controls.Add(gap);
            pnlPrepare.Controls.Add(optionsCard);

            btnLoad.Click += btnLoad_Click;
            btnProcess.Click += btnProcess_Click;
            dgvDraft.CellPainting += dgvDraft_CellPainting;
            // Make the editable cells look like input boxes and keep the typing box clean.
            dgvDraft.EditingControlShowing += (s, e) =>
            {
                TextBox tb = e.Control as TextBox;
                if (tb == null) return;
                tb.BackColor = Color.White;               // white while typing, no gray strip
                tb.BorderStyle = BorderStyle.None;
                tb.MaxLength = (dgvDraft.CurrentCell != null && dgvDraft.CurrentCell.OwningColumn.Name == "Reason") ? 100 : 0;
            };
            dgvDraft.CurrentCellChanged += (s, e) => dgvDraft.Invalidate();
            // Invalid number typed in a cell: show a friendly message instead of the default error dialog.
            dgvDraft.DataError += (s, e) =>
            {
                e.ThrowException = false;
                e.Cancel = true;
                UiMessage.Info("Please enter a valid amount (numbers only). Type 0 if there is none.");
            };
        }

        // =====================================================================
        //  HISTORY PAGE (BUILD UI)
        // =====================================================================

        // Builds the History page (runs grid on top, payslips of the selected run below).
        // Called by: BuildUi.
        private void BuildHistoryPage()
        {
            pnlHistory = new Panel { Name = "pnlHistory", Dock = DockStyle.Fill, Tag = "bg", Visible = false };

            // ---- runs card (top)
            dgvRuns = new DataGridView { Name = "dgvRuns", Dock = DockStyle.Fill };

            btnPrintRegister = Ui.Btn("btnPrintRegister", "Register (Print / PDF)", 190, 36);
            btnExportItems = Ui.Btn("btnExportItems", "Export CSV", 120, 36);
            btnPrintAllSlips = Ui.Btn("btnPrintAllSlips", "All payslips", 130, 36);
            btnVoid = Ui.Btn("btnVoid", "Void payroll", 130, 36);
            ((ModernButton)btnVoid).Kind = ButtonKind.Danger;

            FlowLayoutPanel runButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight
            };
            foreach (Button b in new[] { btnPrintRegister, btnPrintAllSlips, btnExportItems, btnVoid })
            {
                b.Margin = new Padding(10, 0, 0, 0);
                runButtons.Controls.Add(b);
            }

            Label lblRuns = new Label
            {
                Text = "Payroll runs",
                Dock = DockStyle.Fill,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                Tag = "caption",
                Font = Theme.Heading(11f),
                ForeColor = Theme.Navy
            };
            Panel runsBar = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(0, 0, 0, 12) };
            chkHideVoided = new CheckBox
            {
                Name = "chkHideVoided",
                Text = "Hide voided",
                Checked = true,
                AutoSize = false,
                Dock = DockStyle.Right,
                Width = 130,
                Font = Theme.Body(10f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            // Dock order: Fill label first, then Right-docked controls (checkbox sits left of the buttons).
            runsBar.Controls.Add(lblRuns);          // Fill first
            runsBar.Controls.Add(chkHideVoided);    // then Right (sits left of the buttons)
            runsBar.Controls.Add(runButtons);

            CardPanel runsCard = new CardPanel { Name = "runsCard", Dock = DockStyle.Top, Height = 256, Padding = new Padding(14) };
            runsCard.Controls.Add(dgvRuns);
            runsCard.Controls.Add(runsBar);

            // ---- payslips card (bottom)
            dgvItems = new DataGridView { Name = "dgvItems", Dock = DockStyle.Fill };

            txtFind = Ui.Box("txtFind", 100);
            btnFind = Ui.Btn("btnFind", "Search", 90, 34);
            btnShowAll = Ui.Btn("btnShowAll", "Show All", 100, 34);
            btnPrintSlip = Ui.Btn("btnPrintSlip", "Payslip (Print / PDF)", 190, 36);

            Panel findBar = new Panel { Dock = DockStyle.Top, Height = 56 };
            Label capFind = new Label
            {
                Text = "Employee",
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Size = new Size(70, 34),
                Location = new Point(0, 11),
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            InputBox findBox = new InputBox(txtFind);
            findBox.Location = new Point(72, 11);
            findBox.Width = 230;
            btnFind.Location = new Point(312, 10);
            btnShowAll.Location = new Point(412, 10);
            lblSelected = new Label
            {
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(530, 11),
                Height = 34,
                Width = 300,
                UseMnemonic = false,
                Tag = "caption",
                ForeColor = Theme.Muted,
                Font = Theme.Heading(9.5f),
                Text = "Click an employee in the table to print a payslip."
            };
            btnPrintSlip.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnPrintSlip.Location = new Point(findBar.Width - 190, 9);
            findBar.Controls.Add(capFind);
            findBar.Controls.Add(findBox);
            findBar.Controls.Add(btnFind);
            findBar.Controls.Add(btnShowAll);
            findBar.Controls.Add(btnPrintSlip);
            findBar.Controls.Add(lblSelected);
            // Keep the Payslip button at the right edge and stretch the 'Selected' label up to it.
            findBar.Resize += (s, e) =>
            {
                btnPrintSlip.Left = findBar.Width - btnPrintSlip.Width;
                lblSelected.Width = Math.Max(120, btnPrintSlip.Left - lblSelected.Left - 12);
            };

            lblItemsInfo = new Label
            {
                Dock = DockStyle.Top,
                Height = 26,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Tag = "caption",
                ForeColor = Theme.Muted,
                UseMnemonic = false
            };
            lblItemsTotal = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft
            };

            CardPanel itemsCard = new CardPanel { Name = "itemsCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            itemsCard.Controls.Add(dgvItems);
            itemsCard.Controls.Add(lblItemsTotal);
            itemsCard.Controls.Add(lblItemsInfo);
            itemsCard.Controls.Add(findBar);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlHistory.Controls.Add(itemsCard);
            pnlHistory.Controls.Add(gap);
            pnlHistory.Controls.Add(runsCard);

            // Wire up events of the History page. Guard() wraps each action with the common error message.
            dgvItems.SelectionChanged += (s, e) => UpdateSelectedLabel();
            chkHideVoided.CheckedChanged += (s, e) => Guard(() => LoadRuns(SelectedRunId()));
            dgvRuns.SelectionChanged += dgvRuns_SelectionChanged;
            dgvRuns.CellFormatting += dgvRuns_CellFormatting;
            btnFind.Click += (s, e) => Guard(FindEmployee);
            btnShowAll.Click += (s, e) => Guard(ShowRunPayslips);
            txtFind.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Guard(FindEmployee); }
            };
            btnVoid.Click += (s, e) => Guard(VoidSelectedRun);
            btnExportItems.Click += (s, e) => Guard(ExportRun);
            btnPrintRegister.Click += (s, e) => Guard(() => GridTools.ShowPrintChoice(btnPrintRegister,
                () => { PrepareRunMode(); GridTools.PrintPreview(dgvItems, RegisterTitle()); },
                () => { PrepareRunMode(); GridTools.SavePdf(dgvItems, RegisterTitle()); }));
            btnPrintAllSlips.Click += (s, e) => Guard(() => GridTools.ShowPrintChoice(btnPrintAllSlips,
                () => { PrepareRunMode(); GridTools.ShowPreview(PayslipPrinter.Build(AllSlipRows())); },
                () => { PrepareRunMode(); GridTools.SaveDocumentAsPdf(PayslipPrinter.Build(AllSlipRows()), "Payslips_" + CurrentRunLabel()); }));
            btnPrintSlip.Click += (s, e) => Guard(() => GridTools.ShowPrintChoice(btnPrintSlip,
                () => GridTools.ShowPreview(PayslipPrinter.Build(SelectedSlipRows())),
                () => GridTools.SaveDocumentAsPdf(PayslipPrinter.Build(SelectedSlipRows()), "Payslip_" + SelectedEmpId())));
        }

        // =====================================================================
        //  LOAD (FORM LOAD / VIEW SWITCH / HELPERS)
        // =====================================================================
        // Runs once when the form opens: applies theme, blocks Staff, fills the pickers.
        // Calls: Theme.Apply, StrongSelection.
        private void frmPayroll_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);

                if (!Session.IsAdmin)
                {
                    // Safety net: Staff cannot open the payroll page
                    Controls.Clear();
                    Controls.Add(new Label
                    {
                        Text = "Only an Admin can access payroll.",
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font = Theme.Heading(12f),
                        ForeColor = Theme.Muted
                    });
                    return;
                }

                StrongSelection(dgvItems);
                StrongSelection(dgvRuns);

                cmbView.Items.Clear();
                cmbView.Items.AddRange(new object[] { "Prepare payroll", "Payroll history" });

                string[] months = CultureInfo.InvariantCulture.DateTimeFormat.MonthNames.Take(12).ToArray();
                cmbMonth.Items.AddRange(months);
                int thisYear = DateTime.Today.Year;
                for (int y = thisYear - 1; y <= thisYear + 1; y++) cmbYear.Items.Add(y.ToString());
                cmbCutoff.Items.AddRange(new object[] { "1st - 15th", "16th - end of month" });

                cmbMonth.SelectedIndex = DateTime.Today.Month - 1;
                cmbYear.SelectedItem = thisYear.ToString();
                cmbCutoff.SelectedIndex = DateTime.Today.Day <= 15 ? 0 : 1;

                cmbView.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Shows the Prepare or History page depending on cmbView.
        // Called by: cmbView.SelectedIndexChanged. Calls: LoadRuns.
        private void ShowView()
        {
            bool prepare = cmbView.SelectedIndex <= 0;
            pnlPrepare.Visible = prepare;
            pnlHistory.Visible = !prepare;
            if (!prepare) Guard(() => LoadRuns(0));
        }

        // Runs an action and shows the standard error message if it throws (used by all button handlers).
        private void Guard(Action a)
        {
            try { a(); }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        // Server-side style check on the client: throws if the user is not Admin.
        private static void RequireAdminOnly()
        {
            if (!Session.IsAdmin)
                throw new InvalidUserInputException("Only an Admin can access payroll.");
        }

        // =====================================================================
        //  PREPARE PAYROLL (LOAD DRAFT, EDIT, PROCESS)
        // =====================================================================
        // Returns the first and last date of the selected month/cut-off (1-15 or 16-end of month).
        private void GetPeriod(out DateTime start, out DateTime end)
        {
            int year = int.Parse(cmbYear.Text, CultureInfo.InvariantCulture);
            int month = cmbMonth.SelectedIndex + 1;
            if (cmbCutoff.SelectedIndex == 0)
            {
                start = new DateTime(year, month, 1);
                end = new DateTime(year, month, 15);
            }
            else
            {
                start = new DateTime(year, month, 16);
                end = new DateTime(year, month, DateTime.DaysInMonth(year, month));
            }
        }

        // Text of the selected pay period, e.g. 'Mar 1 - Mar 15, 2026'.
        private string PeriodText()
        {
            DateTime s, e;
            GetPeriod(out s, out e);
            return s.ToString("MMM d", CultureInfo.InvariantCulture) + " - " + e.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
        }

        // Load employees button. Calls: LoadDraft.
        private void btnLoad_Click(object sender, EventArgs e)
        {
            Guard(LoadDraft);
        }

        // Builds the editable draft table: one row per eligible employee. Basic pay = monthly salary / 2.
        // DB: vw_Payroll_Eligible (hired on or before the period end); Payroll already processed check on PayrollRuns.
        private void LoadDraft()
        {
            RequireAdminOnly();
            if (cmbMonth.SelectedIndex < 0 || cmbYear.SelectedIndex < 0 || cmbCutoff.SelectedIndex < 0)
                throw new InvalidUserInputException("Please choose the month, year and cut-off.");

            DateTime start, end;
            GetPeriod(out start, out end);

            int already = Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM dbo.PayrollRuns WHERE PeriodStart = @s AND PeriodEnd = @e AND Status = N'Processed'",
                new Dictionary<string, object> { { "@s", start.Date }, { "@e", end.Date } }));
            if (already > 0)
                throw new InvalidUserInputException("Payroll for this period was already processed. See Payroll history.");

            // Eligible employees (active, with salary set).
            DataTable src = DatabaseHelper.GetTable(
                "SELECT EmpID, FullName, DeptName, PosName, MonthlySalary FROM dbo.vw_Payroll_Eligible " +
                "WHERE DateHired <= @e ORDER BY FullName",
                new Dictionary<string, object> { { "@e", end.Date } });

            // Attendance totals of the period (late / half-day / absent / unpaid leave) per employee.
            // DB: function fn_PayrollAttendance (file 29). Days with no attendance record are not deducted.
            Dictionary<string, DataRow> attendance = new Dictionary<string, DataRow>();
            if (chkAutoDeduct.Checked)
            {
                DataTable att = DatabaseHelper.GetTable(
                    "SELECT EmpID, LateDays, LateMinutes, HalfDays, AbsentDays, UnpaidLeaveDays " +
                    "FROM dbo.fn_PayrollAttendance(@s, @e)",
                    new Dictionary<string, object> { { "@s", start.Date }, { "@e", end.Date } });
                foreach (DataRow ar in att.Rows)
                    attendance[Convert.ToString(ar["EmpID"])] = ar;
            }

            // Count active employees whose salary is still 'pending' so we can tell the Admin they were skipped.
            int skipped = Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                "SELECT COUNT(*) FROM dbo.Employees WHERE IsActive = 1 AND MonthlySalary = @p",
                new Dictionary<string, object> { { "@p", SalaryRules.Pending } }));

            // Build the draft table (employees x pay columns).
            DataTable dt = new DataTable();
            dt.Columns.Add("EmpID", typeof(string));
            dt.Columns.Add("FullName", typeof(string));
            dt.Columns.Add("DeptName", typeof(string));
            dt.Columns.Add("PosName", typeof(string));
            dt.Columns.Add("BasicPay", typeof(decimal));
            dt.Columns.Add("Allowance", typeof(decimal));
            dt.Columns.Add("Deductions", typeof(decimal));
            dt.Columns.Add("Reason", typeof(string));
            dt.Columns.Add("NetPay", typeof(decimal));

            foreach (DataRow r in src.Rows)
            {
                decimal monthly = Convert.ToDecimal(r["MonthlySalary"]);
                decimal basic = Math.Round(monthly / 2m, 2, MidpointRounding.AwayFromZero);

                // Suggested deduction + reason from attendance (the Admin can still edit both)
                decimal ded;
                string reason;
                DataRow att;
                if (attendance.TryGetValue(Convert.ToString(r["EmpID"]), out att))
                    ded = AttendanceDeduction(monthly, att, out reason);
                else
                {
                    ded = 0m;
                    reason = "";
                }

                dt.Rows.Add(r["EmpID"], r["FullName"], r["DeptName"], r["PosName"], basic, 0m, ded, reason, basic - ded);
            }
            // Recompute NetPay whenever Allowance/Deductions is edited.
            dt.ColumnChanged += Draft_ColumnChanged;
            _draft = dt;

            dgvDraft.DataSource = _draft;
            dgvDraft.Columns["EmpID"].HeaderText = "Employee ID";
            dgvDraft.Columns["FullName"].HeaderText = "Name";
            dgvDraft.Columns["DeptName"].HeaderText = "Department";
            dgvDraft.Columns["PosName"].HeaderText = "Position";
            dgvDraft.Columns["BasicPay"].HeaderText = "Basic pay";
            dgvDraft.Columns["Allowance"].HeaderText = "Allowance / Bonus";
            dgvDraft.Columns["Deductions"].HeaderText = "Deductions";
            dgvDraft.Columns["Reason"].HeaderText = "Deduction reason";
            dgvDraft.Columns["NetPay"].HeaderText = "Net pay";
            foreach (string n in new[] { "BasicPay", "Allowance", "Deductions", "NetPay" })
                dgvDraft.Columns[n].DefaultCellStyle.Format = "N2";
            Theme.FitColumns(dgvDraft);
            dgvDraft.Columns["Reason"].Tag = 330;          // wide enough for "Late 3x (95 mins), Half-day 1x, Absent 2 days"
            dgvDraft.Columns["Reason"].Width = 330;

            // Only Allowance, Deductions and the reason can be typed in
            dgvDraft.ReadOnly = false;
            dgvDraft.SelectionMode = DataGridViewSelectionMode.CellSelect;     // highlight only the cell you click
            dgvDraft.EditMode = DataGridViewEditMode.EditOnEnter;               // one click = start typing
            foreach (DataGridViewColumn c in dgvDraft.Columns)
            {
                c.ReadOnly = !(c.Name == "Allowance" || c.Name == "Deductions" || c.Name == "Reason");
                // the typing box sits exactly inside the drawn input box
                if (c.Name == "Allowance" || c.Name == "Deductions" || c.Name == "Reason")
                    c.DefaultCellStyle.Padding = new Padding(10, 6, 10, 6);
            }
            dgvDraft.ClearSelection();

            lblDraftInfo.ForeColor = Theme.Muted;
            lblDraftInfo.Text = "Period: " + PeriodText() + "   |   Type the amounts in the boxes. A deduction needs a reason (e.g. Late, Half-day, Absent).";
            if (chkAutoDeduct.Checked)
                lblDraftInfo.Text = "Period: " + PeriodText() + "   |   Deductions were filled from Attendance. You can still edit them. Days without an attendance record are not deducted.";
            if (skipped > 0)
            {
                lblDraftInfo.ForeColor = Color.FromArgb(146, 64, 14);
                lblDraftInfo.Text += "   |   " + skipped + " employee(s) skipped: salary not set.";
            }

            btnProcess.Enabled = _draft.Rows.Count > 0;
            UpdateDraftTotals();

            if (_draft.Rows.Count == 0)
                UiMessage.Info("There are no employees with a salary to pay in this period.");
        }

        // Suggested deduction from the attendance totals of one employee. Returns the amount and the reason text.
        //   Late        = late minutes x (daily rate / hours per day / 60)
        //   Half-day    = 1/2 of the daily rate each
        //   Absent      = 1 daily rate each
        //   Unpaid leave= 1 daily rate each
        // Called by: LoadDraft.
        private static decimal AttendanceDeduction(decimal monthlySalary, DataRow a, out string reason)
        {
            int lateDays = Convert.ToInt32(a["LateDays"]);
            int lateMins = Convert.ToInt32(a["LateMinutes"]);
            int halfDays = Convert.ToInt32(a["HalfDays"]);
            int absentDays = Convert.ToInt32(a["AbsentDays"]);
            int unpaidDays = Convert.ToInt32(a["UnpaidLeaveDays"]);

            decimal daily = monthlySalary / WorkDaysPerMonth;
            decimal perMinute = daily / HoursPerDay / 60m;

            decimal total = 0m;
            List<string> parts = new List<string>();

            if (lateMins > 0)
            {
                total += lateMins * perMinute;
                parts.Add("Late " + lateDays + "x (" + lateMins + " mins)");
            }
            if (halfDays > 0)
            {
                total += halfDays * daily / 2m;
                parts.Add("Half-day " + halfDays + "x");
            }
            if (absentDays > 0)
            {
                total += absentDays * daily;
                parts.Add("Absent " + absentDays + (absentDays == 1 ? " day" : " days"));
            }
            if (unpaidDays > 0)
            {
                total += unpaidDays * daily;
                parts.Add("Unpaid leave " + unpaidDays + (unpaidDays == 1 ? " day" : " days"));
            }

            reason = string.Join(", ", parts);
            return Math.Round(total, 2, MidpointRounding.AwayFromZero);
        }

        // Recalculates NetPay of the edited row.
        // Called by: _draft.ColumnChanged. Calls: UpdateDraftTotals.
        // Net pay = Basic + Allowance - Deductions
        private void Draft_ColumnChanged(object sender, DataColumnChangeEventArgs e)
        {
            if (_updatingNet) return;
            string col = e.Column.ColumnName;
            if (col != "Allowance" && col != "Deductions") return;

            _updatingNet = true;
            try
            {
                if (e.Row[col] is decimal && (decimal)e.Row[col] < 0m) e.Row[col] = 0m;   // no negative amounts

                decimal basic = (decimal)e.Row["BasicPay"];
                decimal allow = (decimal)e.Row["Allowance"];
                decimal ded = (decimal)e.Row["Deductions"];
                e.Row["NetPay"] = basic + allow - ded;
            }
            finally
            {
                _updatingNet = false;
            }
            UpdateDraftTotals();
        }

        // Refreshes the summary line under the draft grid (counts and totals).
        // Called by: LoadDraft, Draft_ColumnChanged.
        private void UpdateDraftTotals()
        {
            if (_draft == null) { lblDraftTotal.Text = ""; return; }
            decimal basic = _draft.AsEnumerable().Sum(r => r.Field<decimal>("BasicPay"));
            decimal allow = _draft.AsEnumerable().Sum(r => r.Field<decimal>("Allowance"));
            decimal ded = _draft.AsEnumerable().Sum(r => r.Field<decimal>("Deductions"));
            decimal net = _draft.AsEnumerable().Sum(r => r.Field<decimal>("NetPay"));
            lblDraftTotal.Text = "Employees: " + _draft.Rows.Count +
                                 "    |    Basic: " + basic.ToString("N2") +
                                 "    |    Allowance: " + allow.ToString("N2") +
                                 "    |    Deductions: " + ded.ToString("N2") +
                                 "    |    Total net pay: " + net.ToString("N2");
        }

        // Custom drawing of editable cells (rounded box, amber = editable, white + blue border = current).
        // Called by: dgvDraft.CellPainting.
        // The Allowance / Deductions cells are drawn as input boxes so it is obvious they can be typed in
        private void dgvDraft_CellPainting(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string n = dgvDraft.Columns[e.ColumnIndex].Name;
            if (n != "Allowance" && n != "Deductions" && n != "Reason") return;

            e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);

            Rectangle box = new Rectangle(e.CellBounds.X + 6, e.CellBounds.Y + 5, e.CellBounds.Width - 12, e.CellBounds.Height - 10);
            DataGridViewCell cur = dgvDraft.CurrentCell;
            bool current = cur != null && cur.RowIndex == e.RowIndex && cur.ColumnIndex == e.ColumnIndex;

            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (System.Drawing.Drawing2D.GraphicsPath path = Ui.RoundRect(box, 5))
            using (SolidBrush fill = new SolidBrush(current ? Color.White : EditBack))
            using (Pen pen = new Pen(current ? Theme.Primary : Theme.BorderStrong, current ? 1.8f : 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            string text = e.FormattedValue == null ? "" : e.FormattedValue.ToString();
            TextRenderer.DrawText(g, text, e.CellStyle.Font,
                new Rectangle(box.X + 4, box.Y, box.Width - 8, box.Height), Theme.TextDark,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            e.Handled = true;
        }

        // Process payroll button. Calls: ProcessPayroll.
        private void btnProcess_Click(object sender, EventArgs e)
        {
            Guard(ProcessPayroll);
        }

        // Validates the draft, asks for confirmation, then saves the whole run in one go.
        // DB: sp_Payroll_Process (@PeriodStart, @PeriodEnd, @Adjustments table) returns the new RunID.
        private void ProcessPayroll()
        {
            RequireAdminOnly();
            dgvDraft.EndEdit();

            if (_draft == null || _draft.Rows.Count == 0)
                throw new InvalidUserInputException("Load the employees first.");

            // Deductions must not be higher than the pay
            foreach (DataRow r in _draft.Rows)
            {
                if (r.Field<decimal>("NetPay") < 0m)
                    throw new InvalidUserInputException("Deductions are higher than the pay of " +
                                                        r.Field<string>("FullName") + " (" + r.Field<string>("EmpID") + ").");
            }

            // Every deduction needs a reason
            foreach (DataRow r in _draft.Rows)
            {
                if (r.Field<decimal>("Deductions") > 0m && string.IsNullOrWhiteSpace(r.Field<string>("Reason")))
                    throw new InvalidUserInputException("Please enter the reason for the deductions of " +
                                                        r.Field<string>("FullName") + " (" + r.Field<string>("EmpID") + ").");
            }

            DateTime start, end;
            GetPeriod(out start, out end);
            decimal totalNet = _draft.AsEnumerable().Sum(r => r.Field<decimal>("NetPay"));

            if (!UiMessage.Confirm("Process payroll for " + PeriodText() + "?" + Environment.NewLine + Environment.NewLine +
                                   "Employees: " + _draft.Rows.Count + Environment.NewLine +
                                   "Total net pay: " + totalNet.ToString("N2") + Environment.NewLine + Environment.NewLine +
                                   "You can void it later if there is a mistake."))
                return;

            // Allowance / deductions typed by the Admin (sent to SQL Server as a table)
            DataTable adj = new DataTable();
            adj.Columns.Add("EmpID", typeof(string));
            adj.Columns.Add("Allowance", typeof(decimal));
            adj.Columns.Add("Deductions", typeof(decimal));
            adj.Columns.Add("Reason", typeof(string));
            foreach (DataRow r in _draft.Rows)
            {
                decimal a = r.Field<decimal>("Allowance");
                decimal d = r.Field<decimal>("Deductions");
                if (a != 0m || d != 0m)
                    adj.Rows.Add(r.Field<string>("EmpID"), a, d, d > 0m ? (r.Field<string>("Reason") ?? "").Trim() : "");
            }

            int runId;
            using (SqlConnection con = DatabaseHelper.GetConnection())
            using (SqlCommand cmd = new SqlCommand("dbo.sp_Payroll_Process", con))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.AddWithValue("@PeriodStart", start.Date);
                cmd.Parameters.AddWithValue("@PeriodEnd", end.Date);
                SqlParameter p = cmd.Parameters.AddWithValue("@Adjustments", adj);
                p.SqlDbType = SqlDbType.Structured;
                p.TypeName = "dbo.PayrollAdjustmentType";
                con.Open();
                runId = Convert.ToInt32(cmd.ExecuteScalar());
            }

            _draft = null;
            dgvDraft.DataSource = null;
            btnProcess.Enabled = false;
            lblDraftTotal.Text = "";
            lblDraftInfo.ForeColor = Theme.Muted;
            lblDraftInfo.Text = "Choose the pay period, then click Load employees.";

            UiMessage.Info("Payroll processed. You can now print the register and the payslips.");

            // Switch to History; _binding stops the view-change event from loading the runs twice.
            _binding = true;
            cmbView.SelectedIndex = 1;      // switch to History (this loads the runs)
            _binding = false;
            LoadRuns(runId);
        }

        // =====================================================================
        //  HISTORY (RUNS, PAYSLIPS, FIND, VOID, EXPORT)
        // =====================================================================
        // Fills the Payroll runs grid and selects the given run (or the first one).
        // DB: vw_PayrollRuns. Called by: ShowView, chkHideVoided, ProcessPayroll, VoidSelectedRun.
        private void LoadRuns(int selectRunId)
        {
            RequireAdminOnly();
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT RunID, PeriodLabel, Status, Employees, TotalBasic, TotalAllowance, TotalDeductions, TotalNet, " +
                "ProcessedBy, ProcessedOn FROM dbo.vw_PayrollRuns " +
                (chkHideVoided.Checked ? "WHERE Status <> N'Voided' " : "") +
                "ORDER BY PeriodStart DESC, RunID DESC");

            _binding = true;
            dgvRuns.DataSource = dt;
            dgvRuns.Columns["RunID"].Visible = false;
            dgvRuns.Columns["PeriodLabel"].HeaderText = "Pay period";
            dgvRuns.Columns["Employees"].HeaderText = "Employees";
            dgvRuns.Columns["TotalBasic"].HeaderText = "Basic";
            dgvRuns.Columns["TotalAllowance"].HeaderText = "Allowance";
            dgvRuns.Columns["TotalDeductions"].HeaderText = "Deductions";
            dgvRuns.Columns["TotalNet"].HeaderText = "Net pay";
            dgvRuns.Columns["ProcessedBy"].HeaderText = "Processed by";
            dgvRuns.Columns["ProcessedOn"].HeaderText = "Processed on";
            foreach (string n in new[] { "TotalBasic", "TotalAllowance", "TotalDeductions", "TotalNet" })
                dgvRuns.Columns[n].DefaultCellStyle.Format = "N2";
            dgvRuns.Columns["ProcessedOn"].DefaultCellStyle.Format = "MM/dd/yyyy hh:mm tt";
            Theme.FitColumns(dgvRuns);

            // select the requested run (or the first one)
            dgvRuns.ClearSelection();
            if (dgvRuns.Rows.Count > 0)
            {
                int pick = 0;
                if (selectRunId > 0)
                {
                    for (int i = 0; i < dgvRuns.Rows.Count; i++)
                        if (Convert.ToInt32(dgvRuns.Rows[i].Cells["RunID"].Value) == selectRunId) { pick = i; break; }
                }
                dgvRuns.Rows[pick].Selected = true;
                dgvRuns.CurrentCell = dgvRuns.Rows[pick].Cells["PeriodLabel"];
            }
            _binding = false;

            _findMode = false;
            txtFind.Clear();
            LoadItemsOfSelectedRun();
        }

        // When another run is clicked, load its payslips. Ignored while _binding is true.
        private void dgvRuns_SelectionChanged(object sender, EventArgs e)
        {
            if (_binding) return;
            Guard(() =>
            {
                _findMode = false;
                txtFind.Clear();
                LoadItemsOfSelectedRun();
            });
        }

        // Grey out the rows of voided runs.
        private void dgvRuns_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;
            object st = dgvRuns.Rows[e.RowIndex].Cells["Status"].Value;
            if (st != null && st.ToString() == "Voided")
                e.CellStyle.ForeColor = MutedGray;
        }

        // Updates the 'Selected: ...' label above the payslip buttons.
        private void UpdateSelectedLabel()
        {
            if (dgvItems.SelectedRows.Count == 0)
            {
                lblSelected.ForeColor = Theme.Muted;
                lblSelected.Text = "Click an employee in the table to print a payslip.";
                return;
            }
            DataRowView v = dgvItems.SelectedRows[0].DataBoundItem as DataRowView;
            if (v == null) return;
            lblSelected.ForeColor = Theme.Primary;
            lblSelected.Text = "Selected: " + Convert.ToString(v.Row["FullName"]) + "  (" + Convert.ToString(v.Row["EmpID"]) + ")";
        }

        // Used by both grids. Called by: frmPayroll_Load.
        // Stronger highlight so the clicked row is easy to see
        private static void StrongSelection(DataGridView g)
        {
            Color back = Color.FromArgb(191, 219, 254);
            g.DefaultCellStyle.SelectionBackColor = back;
            g.DefaultCellStyle.SelectionForeColor = Theme.Navy;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = back;
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = Theme.Navy;
        }

        // Returns RunID of the selected run (0 if none).
        private int SelectedRunId()
        {
            if (dgvRuns.CurrentRow == null) return 0;
            return Convert.ToInt32(dgvRuns.CurrentRow.Cells["RunID"].Value);
        }

        // Returns Status of the selected run ('Processed' / 'Voided').
        private string SelectedRunStatus()
        {
            if (dgvRuns.CurrentRow == null) return "";
            return Convert.ToString(dgvRuns.CurrentRow.Cells["Status"].Value);
        }

        // Returns the period label of the selected run, used in titles and file names.
        private string CurrentRunLabel()
        {
            if (dgvRuns.CurrentRow == null) return "Payroll";
            return Convert.ToString(dgvRuns.CurrentRow.Cells["PeriodLabel"].Value);
        }

        // Title line for the printed register.
        private string RegisterTitle()
        {
            decimal net = (_items == null) ? 0m : _items.AsEnumerable().Sum(r => r.Field<decimal>("NetPay"));
            return "Payroll Register - " + CurrentRunLabel() + "  (Total net pay: " + net.ToString("N2") + ")";
        }

        // Loads payslips of the selected run into the bottom grid.
        // DB: vw_PayrollItems.
        private void LoadItemsOfSelectedRun()
        {
            int id = SelectedRunId();
            if (id == 0)
            {
                BindItems(new DataTable(), false);
                lblItemsInfo.Text = "No payroll has been processed yet.";
                return;
            }
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT ItemID, RunID, PeriodLabel, Status, EmpID, FullName, DeptName, PosName, MonthlySalary, " +
                "BasicPay, Allowance, Deductions, DeductionReason, NetPay FROM dbo.vw_PayrollItems WHERE RunID = @id ORDER BY FullName",
                new Dictionary<string, object> { { "@id", id } });
            BindItems(dt, false);
            lblItemsInfo.Text = "Payslips of " + CurrentRunLabel() + (SelectedRunStatus() == "Voided" ? "  (VOIDED)" : "");
        }

        // Search by employee ID or name across ALL pay periods.
        // DB: vw_PayrollItems (LIKE @k).
        private void FindEmployee()
        {
            RequireAdminOnly();
            string key = txtFind.Text.Trim();
            if (key.Length == 0)
                throw new InvalidUserInputException("Please enter an employee name or ID.");

            DataTable dt = DatabaseHelper.GetTable(
                "SELECT ItemID, RunID, PeriodLabel, Status, EmpID, FullName, DeptName, PosName, MonthlySalary, " +
                "BasicPay, Allowance, Deductions, DeductionReason, NetPay FROM dbo.vw_PayrollItems " +
                "WHERE EmpID LIKE @k OR FullName LIKE @k ORDER BY PeriodStart DESC, FullName",
                new Dictionary<string, object> { { "@k", "%" + key + "%" } });

            _findMode = true;
            BindItems(dt, true);
            lblItemsInfo.Text = "Payroll history of \"" + key + "\" (all pay periods)";
        }

        // Back to the payslips of the selected run (Show All button).
        private void ShowRunPayslips()
        {
            _findMode = false;
            txtFind.Clear();
            LoadItemsOfSelectedRun();
        }

        // Makes sure a run is selected and the grid shows that run before printing/exporting.
        private void PrepareRunMode()
        {
            if (SelectedRunId() == 0)
                throw new InvalidUserInputException("Please select a payroll run first.");
            if (_findMode) ShowRunPayslips();
        }

        // Binds a table to the payslip grid and chooses which columns to show.
        // showPeriod = true in search mode (adds Pay period and Status columns).
        private void BindItems(DataTable dt, bool showPeriod)
        {
            _items = dt;
            dgvItems.DataSource = dt;
            if (dt.Columns.Count == 0) { lblItemsTotal.Text = ""; return; }

            foreach (DataGridViewColumn c in dgvItems.Columns)
                c.Visible = false;

            // columns to show (in this order)
            List<string> show = new List<string>();
            if (showPeriod) { show.Add("PeriodLabel"); }
            show.AddRange(new[] { "EmpID", "FullName", "DeptName", "PosName", "BasicPay", "Allowance", "Deductions", "DeductionReason", "NetPay" });
            if (showPeriod) show.Add("Status");

            for (int i = 0; i < show.Count; i++)
            {
                dgvItems.Columns[show[i]].Visible = true;
                dgvItems.Columns[show[i]].DisplayIndex = i;
            }

            dgvItems.Columns["PeriodLabel"].HeaderText = "Pay period";
            dgvItems.Columns["EmpID"].HeaderText = "Employee ID";
            dgvItems.Columns["FullName"].HeaderText = "Name";
            dgvItems.Columns["DeptName"].HeaderText = "Department";
            dgvItems.Columns["PosName"].HeaderText = "Position";
            dgvItems.Columns["BasicPay"].HeaderText = "Basic pay";
            dgvItems.Columns["Allowance"].HeaderText = "Allowance / Bonus";
            dgvItems.Columns["Deductions"].HeaderText = "Deductions";
            dgvItems.Columns["DeductionReason"].HeaderText = "Deduction reason";
            dgvItems.Columns["NetPay"].HeaderText = "Net pay";
            foreach (string n in new[] { "BasicPay", "Allowance", "Deductions", "NetPay" })
                dgvItems.Columns[n].DefaultCellStyle.Format = "N2";
            Theme.FitColumns(dgvItems);
            dgvItems.ClearSelection();
            UpdateSelectedLabel();

            decimal net = dt.AsEnumerable().Sum(r => r.Field<decimal>("NetPay"));
            lblItemsTotal.Text = "Payslips: " + dt.Rows.Count + "    |    Total net pay: " + net.ToString("N2");
        }

        // =====================================================================
        //  VOID PAYROLL / EXPORT
        // =====================================================================

        // Marks the selected run as Voided so the period can be processed again.
        // DB: sp_Payroll_Void (@RunID). Calls: LoadRuns.
        private void VoidSelectedRun()
        {
            RequireAdminOnly();
            int id = SelectedRunId();
            if (id == 0) throw new InvalidUserInputException("Please select a payroll run first.");
            if (SelectedRunStatus() == "Voided") throw new InvalidUserInputException("This payroll is already voided.");

            if (!UiMessage.Confirm("Void the payroll for " + CurrentRunLabel() + "?" + Environment.NewLine + Environment.NewLine +
                                   "The payslips will no longer count, and you can process this period again."))
                return;

            DatabaseHelper.ExecuteNonQuery("dbo.sp_Payroll_Void",
                new Dictionary<string, object> { { "@RunID", id } }, CommandType.StoredProcedure);

            LoadRuns(id);
            UiMessage.Info("Payroll voided.");
        }

        // Export CSV button for the current run.
        private void ExportRun()
        {
            PrepareRunMode();
            GridTools.ExportCsv(dgvItems, "Payroll_" + CurrentRunLabel().Replace(' ', '_').Replace(',', '_'));
        }

        // =====================================================================
        //  PAYSLIP HELPERS
        // =====================================================================

        // ---- Payslip helpers ----
        // Rows of the current run for printing all payslips (not allowed if voided).
        private List<DataRow> AllSlipRows()
        {
            if (SelectedRunStatus() == "Voided")
                throw new InvalidUserInputException("This payroll was voided. Payslips cannot be printed.");
            if (_items == null || _items.Rows.Count == 0)
                throw new InvalidUserInputException("There is no payslip to print.");
            return _items.AsEnumerable().ToList();
        }

        // The one selected payslip row (checks selection and voided status).
        private DataRow SelectedSlipRow()
        {
            DataGridViewRow gr = dgvItems.CurrentRow;
            if (gr == null || !gr.Selected)
                throw new InvalidUserInputException("Please select an employee in the table first.");
            DataRowView v = gr.DataBoundItem as DataRowView;
            if (v == null) throw new InvalidUserInputException("Please select an employee in the table first.");
            if (Convert.ToString(v.Row["Status"]) == "Voided")
                throw new InvalidUserInputException("This payroll was voided. The payslip cannot be printed.");
            return v.Row;
        }

        // Wrapper: one-row list for PayslipPrinter.Build.
        private List<DataRow> SelectedSlipRows()
        {
            return new List<DataRow> { SelectedSlipRow() };
        }

        // Employee ID of the selected payslip, used in the PDF file name.
        private string SelectedEmpId()
        {
            return Convert.ToString(SelectedSlipRow()["EmpID"]);
        }
    }
}