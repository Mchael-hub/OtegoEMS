using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace OtegoEMS
{
    public partial class frmReports : Form
    {
        #region 1. REPORT DEFINITIONS & UI FIELDS

        // Listahan ng Reports: Key = pangalan sa dropdown, Value = SQL query mula sa database VIEWs.
        // Fixed strings ito kaya walang SQL injection risk.
        private readonly List<KeyValuePair<string, string>> _reports = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("Employees per Position",
                "SELECT * FROM vw_Report_EmployeesPerPosition ORDER BY PosName, FullName"),
            new KeyValuePair<string, string>("Employees per Address",
                "SELECT * FROM vw_Report_EmployeesPerAddress ORDER BY Province, City, Barangay, FullName"),
            new KeyValuePair<string, string>("Employees per Department",
                "SELECT * FROM vw_Report_EmployeesPerDepartment ORDER BY DeptName, FullName"),
            new KeyValuePair<string, string>("Employees per Date of Birth",
                "SELECT * FROM vw_Report_EmployeesPerBirthDate ORDER BY DOB, FullName")
        };

        // Mga controls na ginagawa via code sa BuildUi() (hindi drag-and-drop sa Designer)
        private ComboBox cmbReportType;
        private DataGridView dgvReport;
        private Label lblCount;
        private Button btnGenerate, btnExport, btnPrint;

        #endregion

        #region 2. CONSTRUCTOR & PROGRAMMATIC UI BUILDER (BuildUi)

        public frmReports()
        {
            InitializeComponent();
            BuildUi();
            Load += frmReports_Load;
        }

        private void BuildUi()
        {
            Text = "Summary Reports";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);

            // --- Top Filter & Action Bar Controls ---
            cmbReportType = Ui.Combo("cmbReportType");
            cmbReportType.Width = 300;
            cmbReportType.Location = new Point(14, 18);

            btnGenerate = Ui.Btn("btnGenerate", "Refresh", 110, 36);
            btnExport = Ui.Btn("btnExport", "Export to Excel", 150, 36);
            btnPrint = Ui.Btn("btnPrint", "Print / PDF", 130, 36);
            btnGenerate.Location = new Point(326, 14);
            btnExport.Location = new Point(446, 14);
            btnPrint.Location = new Point(606, 14);

            CardPanel pnlTop = new CardPanel { Name = "pnlTop", Dock = DockStyle.Top, Height = 68 };
            pnlTop.Controls.Add(cmbReportType);
            pnlTop.Controls.Add(btnGenerate);
            pnlTop.Controls.Add(btnExport);
            pnlTop.Controls.Add(btnPrint);

            // --- Main DataGridView & Record Counter ---
            dgvReport = new DataGridView { Name = "dgvReport", Dock = DockStyle.Fill };
            lblCount = new Label
            {
                Name = "lblCount",
                Text = "Records: 0",
                Dock = DockStyle.Bottom,
                Height = 34,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0)
            };

            // DEBUG TIP: Sa WinForms Docking, mahalaga ang pagkakasunod-sunod ng Controls.Add():
            // Fill muna -> Bottom -> Top para hindi matakpan ng DataGridView ang top/bottom panels.
            lblCount.Padding = new Padding(0);
            CardPanel gridCard = new CardPanel { Name = "gridCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvReport);
            gridCard.Controls.Add(lblCount);

            // Spacer panel sa pagitan ng top card at table card (Tag = "bg" para maging gray background)
            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };

            Padding = new Padding(16); // Page margin sa paligid ng cards
            Controls.Add(gridCard);
            Controls.Add(gap);
            Controls.Add(pnlTop);

            // --- Event Subscriptions ---
            cmbReportType.SelectedIndexChanged += cmbReportType_SelectedIndexChanged;
            btnGenerate.Click += btnGenerate_Click;
            btnExport.Click += btnExport_Click;
            btnPrint.Click += btnPrint_Click;
        }

        #endregion

        #region 3. FORM LOAD & BUTTON EVENTS

        private void frmReports_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);

                // Role check: Admin lang ang pwedeng makakita ng Salary History at Activity Log
                // DEBUG TIP: Kung nawawala ang dalawang report na ito, check kung Admin ang naka-login (Session.IsAdmin)
                if (Session.IsAdmin)
                {
                    _reports.Add(new KeyValuePair<string, string>("Salary History",
                        "SELECT * FROM vw_SalaryHistory ORDER BY HistID DESC"));
                    _reports.Add(new KeyValuePair<string, string>("Activity Log (Audit Trail)",
                        "SELECT * FROM vw_AuditLog ORDER BY AuditID DESC"));
                }

                cmbReportType.Items.Clear();
                foreach (KeyValuePair<string, string> r in _reports)
                    cmbReportType.Items.Add(r.Key);

                // Automatic magti-trigger ng SelectedIndexChanged -> GenerateReport()
                cmbReportType.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        private void cmbReportType_SelectedIndexChanged(object sender, EventArgs e)
        {
            GenerateReport();
        }

        private void btnGenerate_Click(object sender, EventArgs e)
        {
            GenerateReport();
        }

        // Export sa CSV file (bubukas sa Microsoft Excel)
        private void btnExport_Click(object sender, EventArgs e)
        {
            try
            {
                GridTools.ExportCsv(dgvReport, cmbReportType.Text.Replace(' ', '_'));
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Nagbubukas ng maliit na dropdown menu sa baba ng Print button (Print Preview vs Save as PDF)
        private void btnPrint_Click(object sender, EventArgs e)
        {
            ContextMenuStrip menu = new ContextMenuStrip
            {
                Font = Theme.Body(10f),
                ShowImageMargin = false
            };
            menu.Items.Add("Print or preview...", null, (s, ev) => RunReportAction(false));
            menu.Items.Add("Save as PDF...", null, (s, ev) => RunReportAction(true));
            menu.Show(btnPrint, new Point(0, btnPrint.Height + 2));
        }

        private void RunReportAction(bool asPdf)
        {
            try
            {
                if (asPdf)
                    GridTools.SavePdf(dgvReport, cmbReportType.Text);
                else
                    GridTools.PrintPreview(dgvReport, cmbReportType.Text);
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        #endregion

        #region 4. DATABASE QUERY & REPORT LOADER (GenerateReport)

        private void GenerateReport()
        {
            if (cmbReportType.SelectedIndex < 0) return;

            try
            {
                Cursor = Cursors.WaitCursor;

                // DEBUG TIP: Kinukuha ang SQL query sa _reports list base sa napiling index sa ComboBox.
                // Kapag nag-SqlException ("Invalid object name 'vw_Report_...'"), check kung na-execute na ang SQL Views script sa SSMS.
                DataTable dt = DatabaseHelper.GetTable(_reports[cmbReportType.SelectedIndex].Value);

                dgvReport.DataSource = dt;
                Theme.FitColumns(dgvReport); // Ina-adjust ang column widths at headers pagkatapos mag-load ng data
                dgvReport.ClearSelection();

                // Bilangin lang ang rows na may actual employee (dahil sa LEFT JOIN, minsan may empty department/position row na walang EmpID)
                if (dt.Columns.Contains("EmpID"))
                {
                    int count = 0;
                    foreach (DataRow row in dt.Rows)
                    {
                        if (row["EmpID"] != DBNull.Value) count++;
                    }
                    lblCount.Text = "Employees listed: " + count + "    |    Rows: " + dt.Rows.Count;
                }
                else
                {
                    lblCount.Text = "Rows: " + dt.Rows.Count;
                }
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        #endregion
    }
}