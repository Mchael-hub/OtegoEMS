using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Charting = System.Windows.Forms.DataVisualization.Charting;

namespace OtegoEMS
{
    // ===== FILE: 16_frmDashboard.cs =====
    // Home page after login. Shows stat cards, employees-per-department chart and this month's birthdays.
    // Admin and Staff can open it; the Monthly payroll card is Admin only.
    // DB: sp_Dashboard_Stats, vw_Dashboard_DeptCount, vw_Birthdays_ThisMonth, dbo.Employees (pending salary count).

    // Create a BLANK Form named frmDashboard, then paste this whole file over it.
    // The code builds the whole design (cards, chart, birthdays). Do NOT double-click the form.
    /// <summary>Dashboard page: summary cards, department chart and birthday list.</summary>
    public partial class frmDashboard : Form
    {
        // ---- Controls ----
        private Label _lblEmployees, _lblNew, _lblPayroll, _lblPaid, _lblBirthdays;
        private Label _lblNotice;
        private Charting.Chart _chart;
        private DataGridView _dgvBirthdays;

        // =====================================================================
        //  CONSTRUCTOR AND LOAD
        // =====================================================================
        // Builds the UI and hooks the Load event. Calls: BuildUi.
        public frmDashboard()
        {
            InitializeComponent();
            BuildUi();                 // built in the constructor so it scales with Windows display scaling
            Load += frmDashboard_Load;
        }

        // Runs when the form opens: applies the theme, then loads the numbers. Calls: RefreshData.
        private void frmDashboard_Load(object sender, EventArgs e)
        {
            Theme.Apply(this);
            RefreshData();
        }

        // =====================================================================
        //  BUILD UI
        // =====================================================================
        // Builds the header, stat cards, chart and birthday grid.
        // Called by: constructor. Calls: MakeCard, BuildChart.
        private void BuildUi()
        {
            string hello = DateTime.Now.Hour < 12 ? "morning" : (DateTime.Now.Hour < 18 ? "afternoon" : "evening");

            // ---- Header: greeting + notice
            Panel header = new Panel { Dock = DockStyle.Top, Height = 80, Tag = "bg" };
            Label lblGreeting = new Label
            {
                Text = "Good " + hello + ", " + Session.FullName,
                Font = Theme.Heading(20f),
                ForeColor = Theme.Navy,
                AutoSize = true,
                Location = new Point(2, 4),
                Tag = "caption"
            };
            _lblNotice = new Label
            {
                Text = "",
                ForeColor = Theme.Muted,
                Font = Theme.Body(10.5f),
                AutoSize = true,
                Location = new Point(4, 50),
                Tag = "caption"
            };
            header.Controls.Add(lblGreeting);
            header.Controls.Add(_lblNotice);

            // ---- Row of 4 stat cards (equal width)
            TableLayoutPanel stats = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                ColumnCount = 4,
                RowCount = 1,
                Tag = "bg"
            };
            // Payroll is confidential: the Monthly payroll card is for Admin only
            int cardCount = Session.IsAdmin ? 5 : 3;
            stats.ColumnCount = cardCount;
            for (int i = 0; i < cardCount; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cardCount));
            stats.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            int col = 0;
            stats.Controls.Add(MakeCard("Total employees", Theme.Primary, out _lblEmployees, 0), col++, 0);
            stats.Controls.Add(MakeCard("New hires this month", Theme.Navy, out _lblNew, 12), col++, 0);
            if (Session.IsAdmin)
                stats.Controls.Add(MakeCard("Monthly payroll", Theme.Primary, out _lblPayroll, 12), col++, 0);
            // Paid this month (Admin only): total net pay of processed payroll runs that end this month
            if (Session.IsAdmin)
                stats.Controls.Add(MakeCard("Paid this month", Theme.Navy, out _lblPaid, 12), col++, 0);
            stats.Controls.Add(MakeCard("Birthdays this month", Theme.Navy, out _lblBirthdays, 12), col++, 0);

            // ---- Chart (left) + Birthdays (right)
            TableLayoutPanel main = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Tag = "bg"
            };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            CardPanel pnlChart = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                Margin = new Padding(0, 0, 7, 0)
            };
            _chart = BuildChart();
            pnlChart.Controls.Add(_chart);

            CardPanel pnlBirthdays = new CardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                Margin = new Padding(7, 0, 0, 0)
            };
            _dgvBirthdays = new DataGridView { Name = "dgvBirthdays", Dock = DockStyle.Fill };
            Label lblBdTitle = new Label
            {
                Text = "Birthdays this month",
                Dock = DockStyle.Top,
                Height = 34,
                Font = Theme.Heading(11.5f),
                ForeColor = Theme.Navy,
                Tag = "caption"
            };
            pnlBirthdays.Controls.Add(_dgvBirthdays);   // Fill first, then Top
            pnlBirthdays.Controls.Add(lblBdTitle);

            main.Controls.Add(pnlChart, 0, 0);
            main.Controls.Add(pnlBirthdays, 1, 0);

            Panel gap1 = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            Panel gap2 = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };

            // Fill first, then Top items (the last one added sits at the very top)
            Padding = new Padding(16);
            Controls.Add(main);
            Controls.Add(gap2);
            Controls.Add(stats);
            Controls.Add(gap1);
            Controls.Add(header);
        }

        // Makes one stat card (colored strip, caption, big number). The value label is returned via out.
        // Called by: BuildUi.
        private CardPanel MakeCard(string caption, Color accent, out Label valueLabel, int leftMargin)
        {
            CardPanel card = new CardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(leftMargin, 0, 0, 0),
                Padding = new Padding(10, 16, 0, 16)
            };
            Panel strip = new Panel { Dock = DockStyle.Left, Width = 4, BackColor = accent, Tag = "keep" };
            Label cap = new Label
            {
                Text = caption,
                ForeColor = Theme.Muted,
                Font = Theme.Body(9.5f),
                AutoSize = true,
                Location = new Point(26, 16),
                Tag = "caption"
            };
            valueLabel = new Label
            {
                Text = "0",
                ForeColor = Theme.Navy,
                Font = Theme.Heading(22f),
                AutoSize = true,
                Location = new Point(24, 42),
                Tag = "caption"
            };
            card.Controls.Add(cap);
            card.Controls.Add(valueLabel);
            card.Controls.Add(strip);
            return card;
        }

        // Builds the empty column chart (Employees per department). Data is filled in RefreshData.
        // Called by: BuildUi.
        private Charting.Chart BuildChart()
        {
            Charting.Chart chart = new Charting.Chart { Dock = DockStyle.Fill, BackColor = Theme.Surface };

            Charting.ChartArea area = new Charting.ChartArea("main");
            area.BackColor = Theme.Surface;
            area.AxisX.Interval = 1;
            area.AxisX.MajorGrid.Enabled = false;
            area.AxisX.LineColor = Theme.Border;
            area.AxisX.LabelStyle.ForeColor = Theme.TextDark;
            area.AxisX.LabelStyle.Font = new Font("Segoe UI", 9f);
            area.AxisY.MajorGrid.LineColor = Theme.Border;
            area.AxisY.LineColor = Theme.Border;
            area.AxisY.LabelStyle.ForeColor = Theme.Muted;
            area.AxisY.LabelStyle.Format = "0";
            chart.ChartAreas.Add(area);

            Charting.Series s = new Charting.Series("Employees");
            s.ChartType = Charting.SeriesChartType.Column;
            s.Color = Theme.Primary;
            s.IsValueShownAsLabel = true;
            s.LabelForeColor = Theme.Navy;
            s.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            s["PointWidth"] = "0.55";
            chart.Series.Add(s);

            chart.Titles.Add(new Charting.Title("Employees per department", Charting.Docking.Top,
                                       new Font("Segoe UI", 11f, FontStyle.Bold), Theme.Navy));
            return chart;
        }

        // =====================================================================
        //  DASHBOARD CARDS AND DATA
        // =====================================================================
        // Loads all dashboard data from the database and fills cards, chart, birthday grid and notice.
        // Calls: sp_Dashboard_Stats, vw_Dashboard_DeptCount, vw_Birthdays_ThisMonth.
        // Called by: frmDashboard_Load.
        private void RefreshData()
        {
            try
            {
                // Stats
                DataRow s = DatabaseHelper.GetTable("sp_Dashboard_Stats", null, CommandType.StoredProcedure).Rows[0];
                _lblEmployees.Text = Convert.ToInt32(s["TotalEmployees"]).ToString("N0");
                _lblNew.Text = Convert.ToInt32(s["NewThisMonth"]).ToString("N0");
                if (_lblPayroll != null) _lblPayroll.Text = "\u20B1" + Convert.ToDecimal(s["TotalPayroll"]).ToString("N0");
                _lblBirthdays.Text = Convert.ToInt32(s["BirthdaysThisMonth"]).ToString("N0");

                // Paid this month: sum of NetPay of Processed (not Voided) payroll runs whose period ends this month
                if (_lblPaid != null)
                {
                    object paid = DatabaseHelper.GetTable(
                        "SELECT ISNULL(SUM(i.NetPay), 0) AS Paid FROM dbo.PayrollItems i " +
                        "INNER JOIN dbo.PayrollRuns r ON r.RunID = i.RunID " +
                        "WHERE r.Status = N'Processed' AND YEAR(r.PeriodEnd) = YEAR(GETDATE()) " +
                        "AND MONTH(r.PeriodEnd) = MONTH(GETDATE())").Rows[0]["Paid"];
                    _lblPaid.Text = "₱" + Convert.ToDecimal(paid).ToString("N0");
                }

                // Chart (List<T> muna bago i-plot)
                List<KeyValuePair<string, int>> depts = new List<KeyValuePair<string, int>>();
                DataTable dtDept = DatabaseHelper.GetTable(
                    "SELECT DeptName, EmpCount FROM vw_Dashboard_DeptCount ORDER BY EmpCount DESC, DeptName");
                foreach (DataRow r in dtDept.Rows)
                    depts.Add(new KeyValuePair<string, int>(r["DeptName"].ToString(), Convert.ToInt32(r["EmpCount"])));

                Charting.Series series = _chart.Series["Employees"];
                series.Points.Clear();
                foreach (KeyValuePair<string, int> d in depts)
                    series.Points.AddXY(d.Key, d.Value);

                // Birthdays
                DataTable bd = DatabaseHelper.GetTable(
                    "SELECT FullName, DeptName, DOB, BirthDay, TurningAge FROM vw_Birthdays_ThisMonth ORDER BY BirthDay, FullName");

                List<string> todayNames = new List<string>();
                foreach (DataRow r in bd.Rows)
                {
                    if (Convert.ToInt32(r["BirthDay"]) == DateTime.Today.Day)
                        todayNames.Add(r["FullName"].ToString());
                }

                // Admin only: remind about employees whose salary is not set yet
                string salaryNote = "";
                if (Session.IsAdmin)
                {
                    int pendingSalary = Convert.ToInt32(DatabaseHelper.ExecuteScalar(
                        "SELECT COUNT(*) FROM dbo.Employees WHERE IsActive = 1 AND MonthlySalary = " +
                        SalaryRules.Pending.ToString(System.Globalization.CultureInfo.InvariantCulture)));
                    if (pendingSalary > 0)
                        salaryNote = "   |   " + pendingSalary + " employee(s) need a salary.";
                }

                _dgvBirthdays.DataSource = bd;
                _dgvBirthdays.Columns["BirthDay"].Visible = false;
                _dgvBirthdays.Columns["FullName"].HeaderText = "Name";
                _dgvBirthdays.Columns["DeptName"].HeaderText = "Department";
                _dgvBirthdays.Columns["DOB"].HeaderText = "Birthday";
                _dgvBirthdays.Columns["DOB"].DefaultCellStyle.Format = "MMM dd";
                _dgvBirthdays.Columns["TurningAge"].HeaderText = "Turning";
                Theme.FitColumns(_dgvBirthdays);
                _dgvBirthdays.ClearSelection();

                foreach (DataGridViewRow row in _dgvBirthdays.Rows)
                {
                    DataRowView drv = row.DataBoundItem as DataRowView;
                    if (drv != null && Convert.ToInt32(drv["BirthDay"]) == DateTime.Today.Day)
                        row.DefaultCellStyle.BackColor = Theme.PrimaryTint;
                }

                // Notice under the greeting
                if (todayNames.Count > 0)
                    _lblNotice.Text = "Birthday today: " + string.Join(", ", todayNames) + ". Say happy birthday!";
                else if (bd.Rows.Count > 0)
                    _lblNotice.Text = bd.Rows.Count + " birthday(s) this month.";
                else
                    _lblNotice.Text = "No birthdays this month.";

                _lblNotice.Text += salaryNote;
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }
    }
}