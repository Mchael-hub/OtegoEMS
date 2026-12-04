using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;                    
using System.Text.RegularExpressions;
using System.Windows.Forms;


namespace OtegoEMS
{
    
    /// <summary>Employee management form (list + details + photo). UI is built in code by BuildUi().</summary>
    public partial class frmEmployee : Form
    {
        // ---- Form state ----
        private byte[] _photoBytes = null;       // photo na pinili
        private bool _photoChanged = false;      // may bagong photo ba?
        private string _selectedEmpID = null;    // EmpID ng napiling row (null = bagong employee)

        // Live search: maghihintay ng 350ms matapos mag-type bago mag-search
        // ---- Search timer (debounce for live search) ----
        private readonly Timer _searchTimer = new Timer { Interval = 350 };

        // Mga column na ipapakita sa grid (List<T> in-memory)
        // ---- Grid / search settings ----
        private readonly List<string> _visibleColumns = new List<string>
        {
            "EmpID", "FullName", "DeptName", "PosName", "Age", "YearsOfService", "MonthlySalary", "EmploymentStatus"
        };

        // Mapping ng cmbSearchBy -> value ng @SearchBy sa stored procedure
        private Panel _pnlDetails;
        private readonly string[] _searchKeys = { "ID", "NAME", "SSS", "TIN" };

        // ---------- Mga control (ginagawa ng code, hindi ng Designer) ----------
        private TextBox txtEmpID, txtFullName, txtStreet, txtBarangay, txtCity, txtProvince,
                        txtMobile, txtEmail, txtSSS, txtTIN, txtGuardianName, txtGuardianRelation,
                        txtGuardianContact, txtJobTitle, txtSalary, txtSearch;
        private ComboBox cmbGender, cmbCivilStatus, cmbDepartment, cmbPosition, cmbSearchBy, cmbStatus;
        private DateTimePicker dtpDOB, dtpDateHired;
        private Label lblAge, lblService, lblTotal;
        private PictureBox picEmployee;
        private Button btnUploadPhoto, btnAdd, btnUpdate, btnDelete, btnClear, btnSearch, btnShowAll;
        private DataGridView dgvEmployees;
        private ErrorMarker errorProvider1 = new ErrorMarker();    // red field look (no icons)

        // =====================================================================
        //  CONSTRUCTOR + BUILD UI
        // =====================================================================
        // Creates the form, builds the controls in code, then hooks the Load event.
        public frmEmployee()
        {
            InitializeComponent();
            BuildUi();
            Load += frmEmployee_Load;
        }

        // Creates all controls and layout (left = details form, right = buttons + search + grid) and hooks click events.
        // Called by: constructor.
        private void BuildUi()
        {
            Text = "Employees";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);
            errorProvider1.ContainerControl = this;

            // ---- Mga control
            txtEmpID = Ui.Box("txtEmpID", 10);
            txtFullName = Ui.Box("txtFullName", 150);
            txtStreet = Ui.Box("txtStreet", 150);
            txtBarangay = Ui.Box("txtBarangay", 100);
            txtCity = Ui.Box("txtCity", 100);
            txtProvince = Ui.Box("txtProvince", 100);

            txtMobile = Ui.Box("txtMobile", 11);
            txtEmail = Ui.Box("txtEmail", 100);
            txtSSS = Ui.Box("txtSSS", 10);
            txtTIN = Ui.Box("txtTIN", 12);
            txtGuardianName = Ui.Box("txtGuardianName", 150);
            txtGuardianRelation = Ui.Box("txtGuardianRelation", 50);
            txtGuardianContact = Ui.Box("txtGuardianContact", 11);
            txtJobTitle = Ui.Box("txtJobTitle", 100);
            txtSalary = Ui.Box("txtSalary", 12);
            txtSearch = Ui.Box("txtSearch", 100);

            cmbGender = Ui.Combo("cmbGender");
            cmbCivilStatus = Ui.Combo("cmbCivilStatus");
            cmbDepartment = Ui.Combo("cmbDepartment");
            cmbPosition = Ui.Combo("cmbPosition");
            cmbSearchBy = Ui.Combo("cmbSearchBy");
            cmbStatus = Ui.Combo("cmbStatus");        // Active / Inactive (Inactive = not paid in payroll)

            dtpDOB = Ui.Date("dtpDOB");
            dtpDateHired = Ui.Date("dtpDateHired");
            lblAge = Ui.Lbl("lblAge", "Age: 0");
            lblService = Ui.Lbl("lblService", "Years of service: 0");

            picEmployee = new PictureBox
            {
                Name = "picEmployee",
                Size = new Size(150, 150),
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom
            };

            btnUploadPhoto = Ui.Btn("btnUploadPhoto", "Upload Photo", 150, 34);
            btnAdd = Ui.Btn("btnAdd", "Add", 110, 36);
            btnUpdate = Ui.Btn("btnUpdate", "Update", 110, 36);
            btnDelete = Ui.Btn("btnDelete", "Delete", 110, 36);
            btnClear = Ui.Btn("btnClear", "Clear", 110, 36);
            btnSearch = Ui.Btn("btnSearch", "Search", 90, 34);
            btnShowAll = Ui.Btn("btnShowAll", "Show All", 100, 34);

            dgvEmployees = new DataGridView { Name = "dgvEmployees", Dock = DockStyle.Fill };
            lblTotal = new Label
            {
                Name = "lblTotal",
                Text = "Total: 0",
                Dock = DockStyle.Bottom,
                Height = 34,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 0, 0)
            };

            // ---- Kaliwa: form ng detalye (pwedeng i-scroll)
            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MaximumSize = new Size(510, 0),
                WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight,
                Location = new Point(14, 12)
            };
            flow.Controls.Add(Ui.Field("Employee ID (auto)", txtEmpID, 240));
            flow.Controls.Add(Ui.Field("Gender *", cmbGender, 240));
            flow.Controls.Add(Ui.Field("Full name *", txtFullName, 490));
            flow.Controls.Add(Ui.Field("Street *", txtStreet, 490));
            flow.Controls.Add(Ui.Field("Barangay *", txtBarangay, 240));
            flow.Controls.Add(Ui.Field("City *", txtCity, 240));
            flow.Controls.Add(Ui.Field("Province *", txtProvince, 240));
            flow.Controls.Add(Ui.Field("Civil status *", cmbCivilStatus, 240));
            flow.Controls.Add(Ui.Field("Date of birth *", dtpDOB, 240, 84, lblAge));
            flow.Controls.Add(Ui.Field("Mobile (11 digits) *", txtMobile, 240, 84));
            flow.Controls.Add(Ui.Field("Email (optional)", txtEmail, 490));
            flow.Controls.Add(Ui.Field("SSS (10 digits) *", txtSSS, 240));
            flow.Controls.Add(Ui.Field("TIN (12 digits) *", txtTIN, 240));
            flow.Controls.Add(Ui.Field("Emergency guardian name *", txtGuardianName, 490));
            flow.Controls.Add(Ui.Field("Guardian relationship *", txtGuardianRelation, 240));
            flow.Controls.Add(Ui.Field("Guardian contact (11 digits) *", txtGuardianContact, 240));
            flow.Controls.Add(Ui.Field("Department *", cmbDepartment, 240));
            flow.Controls.Add(Ui.Field("Position *", cmbPosition, 240));
            flow.Controls.Add(Ui.Field("Job title *", txtJobTitle, 240));
            // Salary is confidential: only Admin sees and edits it
            if (Session.IsAdmin) flow.Controls.Add(Ui.Field("Monthly salary *", txtSalary, 240));
            flow.Controls.Add(Ui.Field("Date hired *", dtpDateHired, 240, 84, lblService));
            flow.Controls.Add(Ui.Field("Employment status *", cmbStatus, 240));

            Panel pnlDetails = new Panel { Name = "pnlDetails", Dock = DockStyle.Fill, AutoScroll = true };
            _pnlDetails = pnlDetails;
            pnlDetails.Controls.Add(flow);

            // ---- Kanan (itaas): photo at mga button
            CardPanel pnlTop = new CardPanel { Name = "pnlTop", Dock = DockStyle.Top, Height = 220 };
            picEmployee.Location = new Point(14, 14);
            btnUploadPhoto.Location = new Point(14, 172);
            btnAdd.Location = new Point(200, 14);
            btnUpdate.Location = new Point(320, 14);
            btnDelete.Location = new Point(200, 62);
            btnClear.Location = new Point(320, 62);
            pnlTop.Controls.Add(picEmployee);
            pnlTop.Controls.Add(btnUploadPhoto);
            pnlTop.Controls.Add(btnAdd);
            pnlTop.Controls.Add(btnUpdate);
            pnlTop.Controls.Add(btnDelete);
            pnlTop.Controls.Add(btnClear);

            // ---- Kanan: search + grid (Fill muna, saka Bottom, saka Top)
            CardPanel gridCard = new CardPanel { Name = "gridCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            lblTotal.Padding = new Padding(0);
            gridCard.Controls.Add(dgvEmployees);
            gridCard.Controls.Add(lblTotal);
            gridCard.Controls.Add(Ui.SearchBar(cmbSearchBy, txtSearch, btnSearch, btnShowAll));

            // Admin only: warning bar listing employees whose salary is not set yet
            if (Session.IsAdmin)
                gridCard.Controls.Add(BuildSalaryNotice());

            Panel gapTop = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            Panel pnlRight = new Panel { Name = "pnlRight", Dock = DockStyle.Fill, Tag = "bg" };
            pnlRight.Controls.Add(gridCard);
            pnlRight.Controls.Add(gapTop);
            pnlRight.Controls.Add(pnlTop);

            // Left card holds the details form
            CardPanel leftCard = new CardPanel { Name = "leftCard", Dock = DockStyle.Left, Width = 565, Padding = new Padding(4) };
            leftCard.Controls.Add(pnlDetails);
            Panel gapLeft = new Panel { Dock = DockStyle.Left, Width = 14, Tag = "bg" };

            Padding = new Padding(16);    // page margin around the cards
            Controls.Add(pnlRight);
            Controls.Add(gapLeft);
            Controls.Add(leftCard);

            // ---- Events
            btnAdd.Click += btnAdd_Click;
            btnUpdate.Click += btnUpdate_Click;
            btnDelete.Click += btnDelete_Click;
            btnClear.Click += btnClear_Click;
            btnSearch.Click += btnSearch_Click;
            btnShowAll.Click += btnShowAll_Click;
            btnUploadPhoto.Click += btnUploadPhoto_Click;
            dgvEmployees.CellClick += dgvEmployees_CellClick;
            dgvEmployees.CellFormatting += dgvEmployees_CellFormatting;
        }

        // =====================================================================
        //  FORM LOAD
        // =====================================================================
        // Runs once when the form opens: applies theme, hooks key filters / live search, loads combos and grid.
        // Calls: SetupStaticCombos, LoadLookups, LoadEmployees, ClearForm.
        private void frmEmployee_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);
                errorProvider1.BlinkStyle = ErrorBlinkStyle.NeverBlink;
                lblAge.ForeColor = Theme.Primary;
                lblService.ForeColor = Theme.Primary;
                lblTotal.ForeColor = Theme.Navy;

                // Numbers lang sa SSS / TIN / Mobile / Guardian contact
                txtSSS.KeyPress += DigitsOnly_KeyPress;
                txtTIN.KeyPress += DigitsOnly_KeyPress;
                txtMobile.KeyPress += DigitsOnly_KeyPress;
                txtGuardianContact.KeyPress += DigitsOnly_KeyPress;
                txtSalary.KeyPress += Decimal_KeyPress;

                // Age / Years of service: update agad kapag nagpalit ng date
                dtpDOB.ValueChanged += (s, ev) => UpdateComputed();
                dtpDateHired.ValueChanged += (s, ev) => UpdateComputed();

                // Live search
                _searchTimer.Tick += (s, ev) => { _searchTimer.Stop(); RunSearch(false); };
                txtSearch.TextChanged += (s, ev) => { _searchTimer.Stop(); _searchTimer.Start(); };
                cmbSearchBy.SelectedIndexChanged += (s, ev) =>
                {
                    if (txtSearch.Text.Trim().Length > 0) { _searchTimer.Stop(); _searchTimer.Start(); }
                };
                FormClosed += (s, ev) => _searchTimer.Dispose();

                txtEmpID.ReadOnly = true;     // auto-generated ang ID

                SetupStaticCombos();
                LoadLookups();
                LoadEmployees();     // kunin lahat ng ACTIVE (hindi soft-deleted) at ilagay sa grid
                ClearForm();

                // Always start at the top of the details form
                _pnlDetails.AutoScrollPosition = new Point(0, 0);
                Shown += (s, ev) => _pnlDetails.AutoScrollPosition = new Point(0, 0);
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Fills the fixed dropdowns (Gender, Civil Status, Search By). Called by: frmEmployee_Load.
        private void SetupStaticCombos()
        {
            cmbGender.Items.Clear();
            cmbGender.Items.AddRange(new object[] { "Male", "Female", "Other" });

            cmbCivilStatus.Items.Clear();
            cmbCivilStatus.Items.AddRange(new object[] { "Single", "Married", "Widowed", "Separated", "Divorced" });

            cmbStatus.Items.Clear();
            cmbStatus.Items.AddRange(new object[] { "Active", "Inactive" });

            cmbSearchBy.Items.Clear();
            cmbSearchBy.Items.AddRange(new object[] { "Employee ID", "Name", "SSS", "TIN" });
            cmbSearchBy.SelectedIndex = 1;
        }

        // Department at Position dropdowns (List<ComboItem> galing sa SqlDataReader)
        // Loads Department and Position dropdowns from the Departments / Positions tables (active only). Called by: frmEmployee_Load.
        private void LoadLookups()
        {
            List<ComboItem> depts = DatabaseHelper.GetComboItems(
                "SELECT DeptCode, DeptName FROM Departments WHERE IsActive = 1 ORDER BY DeptName");
            cmbDepartment.DataSource = null;
            cmbDepartment.DisplayMember = "Text";
            cmbDepartment.ValueMember = "Value";
            cmbDepartment.DataSource = depts;
            cmbDepartment.SelectedIndex = -1;

            List<ComboItem> positions = DatabaseHelper.GetComboItems(
                "SELECT PosCode, PosName FROM Positions WHERE IsActive = 1 ORDER BY PosName");
            cmbPosition.DataSource = null;
            cmbPosition.DisplayMember = "Text";
            cmbPosition.ValueMember = "Value";
            cmbPosition.DataSource = positions;
            cmbPosition.SelectedIndex = -1;
        }

        // =====================================================================
        //  DATAGRIDVIEW LOADING
        // =====================================================================
        // ---- Grid data + salary notice controls ----
        private DataTable _allEmployees;
        private Panel _noticeWrap;
        private Label _lblNotice;

        // Loads all ACTIVE employees from vw_EmployeeList and shows them in the grid.
        // Called by: frmEmployee_Load, after Add / Update / Delete, Show All.
        private void LoadEmployees()
        {
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT * FROM vw_EmployeeList WHERE IsActive = 1 ORDER BY EmpID");
            _allEmployees = dt;
            BindGrid(dt);
            UpdateSalaryNotice();
        }

        // ---- "Salary not set" warning (Admin only) ----
        private static readonly Color NoticeBack = ColorTranslator.FromHtml("#FEF3C7");
        private static readonly Color NoticeText = ColorTranslator.FromHtml("#92400E");

        // Builds the amber warning bar (Admin only) for employees with no salary yet. Called by: BuildUi.
        private Panel BuildSalaryNotice()
        {
            _noticeWrap = new Panel
            {
                Dock = DockStyle.Top,
                Height = 54,
                Padding = new Padding(0, 0, 0, 10),
                BackColor = Color.White,
                Tag = "keep",
                Visible = false
            };

            Panel notice = new Panel { Dock = DockStyle.Fill, BackColor = NoticeBack, Tag = "keep" };
            _lblNotice = new Label
            {
                AutoSize = false,
                ForeColor = NoticeText,
                Font = Theme.Body(9.5f),
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(12, 0),
                Size = new Size(400, 44),
                Tag = "caption"
            };

            ModernButton btnShow = new ModernButton
            {
                Text = "Show them",
                Kind = ButtonKind.Outline,
                Size = new Size(110, 30),
                Font = Theme.Heading(9.5f)
            };
            btnShow.Click += btnShowPending_Click;

            notice.Resize += (s, e) =>
            {
                btnShow.Location = new Point(Math.Max(notice.Width - btnShow.Width - 10, 0),
                                             Math.Max((notice.Height - btnShow.Height) / 2, 0));
                _lblNotice.Width = Math.Max(btnShow.Left - 20, 50);
                _lblNotice.Height = notice.Height;
            };

            notice.Controls.Add(_lblNotice);
            notice.Controls.Add(btnShow);
            _noticeWrap.Controls.Add(notice);
            return _noticeWrap;
        }

        // Shows / hides the warning bar and sets how many employees have no salary yet. Called by: LoadEmployees.
        private void UpdateSalaryNotice()
        {
            if (_noticeWrap == null || _allEmployees == null) return;

            int pending = _allEmployees.Select("MonthlySalary = " +
                SalaryRules.Pending.ToString(CultureInfo.InvariantCulture)).Length;

            _noticeWrap.Visible = pending > 0;
            if (pending > 0)
            {
                _lblNotice.Text = pending + (pending == 1 ? " employee has" : " employees have") +
                                  " no salary set yet. Select the employee and enter the salary.";
            }
        }

        // "Show them" button: filters the grid to employees with salary not set.
        private void btnShowPending_Click(object sender, EventArgs e)
        {
            try
            {
                DataRow[] rows = _allEmployees.Select("MonthlySalary = " +
                    SalaryRules.Pending.ToString(CultureInfo.InvariantCulture));
                if (rows.Length == 0) return;
                BindGrid(rows.CopyToDataTable());
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Highlight the "Not set" salaries in amber (Admin only)
        private void dgvEmployees_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            // "Inactive" status is shown in red text
            if (e.RowIndex >= 0 && dgvEmployees.Columns[e.ColumnIndex].Name == "EmploymentStatus"
                && Convert.ToString(e.Value) == "Inactive")
            {
                e.CellStyle.ForeColor = Color.FromArgb(185, 28, 28);
                e.CellStyle.SelectionForeColor = Color.FromArgb(185, 28, 28);
            }

            if (!Session.IsAdmin || e.RowIndex < 0 || !(e.Value is decimal)) return;
            if (dgvEmployees.Columns[e.ColumnIndex].Name != "MonthlySalary") return;
            if ((decimal)e.Value != SalaryRules.Pending) return;

            e.Value = "Not set";
            e.CellStyle.BackColor = NoticeBack;
            e.CellStyle.ForeColor = NoticeText;
            e.CellStyle.SelectionBackColor = NoticeBack;
            e.CellStyle.SelectionForeColor = NoticeText;
            e.FormattingApplied = true;
        }

        // Puts a DataTable in the grid, sets header texts, hides salary from Staff and updates the total label.
        // Called by: LoadEmployees, RunSearch, btnShowPending_Click.
        private void BindGrid(DataTable dt)
        {
            // Local processing muna gamit ang List<decimal> bago i-bind
            // Inactive employees are not counted in the total payroll
            List<decimal> salaries = dt.AsEnumerable()
                                       .Where(r => r.Field<bool>("IsWorking"))
                                       .Select(r => r.Field<decimal>("MonthlySalary"))
                                       .ToList();
            lblTotal.Text = "Total Employees: " + dt.Rows.Count;
            if (Session.IsAdmin)
                lblTotal.Text += "    |    Total Monthly Payroll: " + salaries.Sum().ToString("N2");

            // Show only the columns in _visibleColumns (MonthlySalary is Admin only)
            dgvEmployees.DataSource = dt;

            foreach (DataGridViewColumn col in dgvEmployees.Columns)
                col.Visible = _visibleColumns.Contains(col.Name) && (Session.IsAdmin || col.Name != "MonthlySalary");

            dgvEmployees.Columns["EmpID"].HeaderText = "ID";
            dgvEmployees.Columns["FullName"].HeaderText = "Name";
            dgvEmployees.Columns["DeptName"].HeaderText = "Department";
            dgvEmployees.Columns["PosName"].HeaderText = "Position";
            dgvEmployees.Columns["Age"].HeaderText = "Age";
            dgvEmployees.Columns["YearsOfService"].HeaderText = "Yrs";
            dgvEmployees.Columns["EmploymentStatus"].HeaderText = "Status";
            dgvEmployees.Columns["MonthlySalary"].HeaderText = "Salary";
            dgvEmployees.Columns["MonthlySalary"].DefaultCellStyle.Format = "N2";
            // Smaller text and tighter padding for this narrow grid so the columns are not cut ("...")
            dgvEmployees.DefaultCellStyle.Font = Theme.Body(8.5f);
            dgvEmployees.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            dgvEmployees.ColumnHeadersDefaultCellStyle.Font = Theme.Heading(8.5f);
            dgvEmployees.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            dgvEmployees.RowTemplate.Height = 28;
            Theme.FitColumns(dgvEmployees);
            dgvEmployees.ClearSelection();
        }

        // =====================================================================
        //  ROLE / BUTTON STATES  (Admin = lahat, Staff = view-only)
        // =====================================================================
        // Enables Add when no row is selected; Update / Delete when a row is selected. Called by: ClearForm, dgvEmployees_CellClick.
        private void UpdateButtons()
        {
            bool hasSelection = _selectedEmpID != null;

            // Admin and Staff can add / update / delete (soft delete, recorded in AuditLog).
            btnAdd.Enabled = !hasSelection;
            btnUpdate.Enabled = hasSelection;
            btnDelete.Enabled = hasSelection;
            btnUploadPhoto.Enabled = true;
        }

        // =====================================================================
        //  AUTO ID + COMPUTED FIELDS
        // =====================================================================
        // Gets the next EmpID from sp_Employee_NextID and shows it in txtEmpID. Called by: ClearForm, btnAdd_Click (on duplicate ID).
        private void GenerateEmployeeId()
        {
            object next = DatabaseHelper.ExecuteScalar("sp_Employee_NextID", null, CommandType.StoredProcedure);
            txtEmpID.Text = Convert.ToString(next);
        }

        // Returns full years from a date until today (used for Age and Years of service).
        private static int YearsSince(DateTime from)
        {
            DateTime today = DateTime.Today;
            int years = today.Year - from.Year;
            if (from.Date > today.AddYears(-years)) years--;
            return Math.Max(years, 0);
        }

        // Refreshes the Age and Years of service labels (also shows birthday notice). Called by: date pickers, ClearForm, dgvEmployees_CellClick.
        private void UpdateComputed()
        {
            DateTime dob = dtpDOB.Value.Date;
            lblAge.Text = "Age: " + YearsSince(dob);

            if (dob.Month == DateTime.Today.Month)
            {
                lblAge.Text += (dob.Day == DateTime.Today.Day) ? "  (Birthday today!)" : "  (Birthday this month)";
            }

            int service = YearsSince(dtpDateHired.Value.Date);
            lblService.Text = "Years of service: " + service;
        }

        // =====================================================================
        //  VALIDATION (ErrorProvider + Custom Exception)
        // =====================================================================
        // Checks all fields and marks wrong ones in red. Throws InvalidUserInputException if there is any error.
        // Called by: btnAdd_Click, btnUpdate_Click. Calls: Check.
        private void ValidateInputs()
        {
            errorProvider1.Clear();
            _firstInvalid = null;
            List<string> errors = new List<string>();

            Check(txtEmpID, string.IsNullOrWhiteSpace(txtEmpID.Text), "Employee ID is required.", errors);
            Check(txtFullName, string.IsNullOrWhiteSpace(txtFullName.Text), "Full name is required.", errors);
            Check(txtStreet, string.IsNullOrWhiteSpace(txtStreet.Text), "Street is required.", errors);
            Check(txtBarangay, string.IsNullOrWhiteSpace(txtBarangay.Text), "Barangay is required.", errors);
            Check(txtCity, string.IsNullOrWhiteSpace(txtCity.Text), "City is required.", errors);
            Check(txtProvince, string.IsNullOrWhiteSpace(txtProvince.Text), "Province is required.", errors);

            Check(dtpDOB, dtpDOB.Value.Date > DateTime.Today.AddYears(-18),
                  "Employee must be at least 18 years old.", errors);
            Check(cmbGender, cmbGender.SelectedIndex < 0, "Please select a gender.", errors);
            Check(cmbCivilStatus, cmbCivilStatus.SelectedIndex < 0, "Please select a civil status.", errors);

            // Regex ^\d{11}$ = exactly 11 digits
            Check(txtMobile, !Regex.IsMatch(txtMobile.Text.Trim(), @"^\d{11}$"),
                  "Mobile number must be exactly 11 digits.", errors);

            // Email is optional: validate format only when something is typed
            if (!string.IsNullOrWhiteSpace(txtEmail.Text))
            {
                Check(txtEmail, !Regex.IsMatch(txtEmail.Text.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"),
                      "Email format is invalid.", errors);
            }

            // SSS = exactly 10 digits, TIN = exactly 12 digits
            Check(txtSSS, !Regex.IsMatch(txtSSS.Text.Trim(), @"^\d{10}$"),
                  "SSS must be exactly 10 digits.", errors);
            Check(txtTIN, !Regex.IsMatch(txtTIN.Text.Trim(), @"^\d{12}$"),
                  "TIN must be exactly 12 digits.", errors);

            Check(txtGuardianName, string.IsNullOrWhiteSpace(txtGuardianName.Text),
                  "Guardian name is required.", errors);
            Check(txtGuardianRelation, string.IsNullOrWhiteSpace(txtGuardianRelation.Text),
                  "Guardian relationship is required.", errors);
            Check(txtGuardianContact, !Regex.IsMatch(txtGuardianContact.Text.Trim(), @"^\d{11}$"),
                  "Guardian contact must be exactly 11 digits.", errors);

            Check(cmbDepartment, cmbDepartment.SelectedIndex < 0, "Please select a department.", errors);
            Check(cmbPosition, cmbPosition.SelectedIndex < 0, "Please select a position.", errors);
            Check(txtJobTitle, string.IsNullOrWhiteSpace(txtJobTitle.Text), "Job title is required.", errors);
            Check(dtpDateHired, dtpDateHired.Value.Date > DateTime.Today, "Date hired cannot be in the future.", errors);

            decimal salary;
            bool salaryOk = decimal.TryParse(txtSalary.Text.Trim(), NumberStyles.Number,
                                             CultureInfo.InvariantCulture, out salary) && salary > 0;
            Check(txtSalary, !salaryOk, "Monthly salary must be a number greater than 0.", errors);

            if (errors.Count > 0)
            {
                // Take the user to the first problem; hover a red field to read its message
                if (_firstInvalid != null) _firstInvalid.Focus();

                if (errors.Count == 1)
                    throw new InvalidUserInputException(errors[0]);

                throw new InvalidUserInputException("Some information is missing or invalid." + Environment.NewLine + "Please review the fields highlighted in red.");
            }
        }

        // First control with an error (gets the focus). Reset in ValidateInputs.
        private Control _firstInvalid;

        // Helper for ValidateInputs: if isInvalid, marks the control in red and adds the message to the list.
        private void Check(Control control, bool isInvalid, string message, List<string> errors)
        {
            if (isInvalid)
            {
                // Combo boxes and date pickers: place the icon inside the control, not outside the card
                errorProvider1.SetError(control, message);
                errors.Add(message);
                if (_firstInvalid == null) _firstInvalid = control;
            }
        }

        // =====================================================================
        //  PARAMETERS para sa stored procedures
        // =====================================================================
        // Builds the @parameters for sp_Employee_Insert (isNew = true) or sp_Employee_Update (isNew = false).
        // Called by: btnAdd_Click, btnUpdate_Click.
        private Dictionary<string, object> BuildParams(bool isNew)
        {
            decimal salary = decimal.Parse(txtSalary.Text.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture);

            return new Dictionary<string, object>
            {
                { "@EmpID", isNew ? txtEmpID.Text.Trim() : _selectedEmpID },
                { "@FullName", txtFullName.Text.Trim() },
                { "@Street", txtStreet.Text.Trim() },
                { "@Barangay", txtBarangay.Text.Trim() },
                { "@City", txtCity.Text.Trim() },
                { "@Province", txtProvince.Text.Trim() },
                { "@DOB", dtpDOB.Value.Date },
                { "@Gender", cmbGender.SelectedItem.ToString() },
                { "@Mobile", txtMobile.Text.Trim() },
                { "@Email", string.IsNullOrWhiteSpace(txtEmail.Text) ? null : txtEmail.Text.Trim() },
                { "@CivilStatus", cmbCivilStatus.SelectedItem.ToString() },
                { "@SSS", txtSSS.Text.Trim() },
                { "@TIN", txtTIN.Text.Trim() },
                { "@GuardianName", txtGuardianName.Text.Trim() },
                { "@GuardianRelation", txtGuardianRelation.Text.Trim() },
                { "@GuardianContact", txtGuardianContact.Text.Trim() },
                { "@DeptCode", cmbDepartment.SelectedValue.ToString() },
                { "@PosCode", cmbPosition.SelectedValue.ToString() },
                { "@JobTitle", txtJobTitle.Text.Trim() },
                { "@DateHired", dtpDateHired.Value.Date },
                { "@MonthlySalary", salary },
                { "@IsWorking", cmbStatus.SelectedIndex != 1 },     // Inactive (index 1) = false
                // Sa update: NULL = huwag baguhin ang lumang photo
                { "@Photo", isNew ? _photoBytes : (_photoChanged ? _photoBytes : null) }
            };
        }

        // =====================================================================
        //  BUTTON EVENTS
        // =====================================================================
        // Add button: validate, then sp_Employee_Insert. Error 50001 = ID already taken, so a new ID is generated.
        private void btnAdd_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireLogin();
                ValidateInputs();
                DatabaseHelper.ExecuteNonQuery("sp_Employee_Insert", BuildParams(true), CommandType.StoredProcedure);

                UiMessage.Info("Employee added successfully!");
                LoadEmployees();
                ClearForm();
            }
            catch (SqlException ex)
            {
                UiMessage.ShowError(ex);
                if (ex.Number == 50001)       // may ibang user na nakakuha na ng ID na ito
                {
                    try { GenerateEmployeeId(); } catch (Exception) { }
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

        // Update button: needs a selected row, validates, asks to confirm, then sp_Employee_Update.
        private void btnUpdate_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireLogin();
                if (_selectedEmpID == null)
                    throw new InvalidUserInputException("Select an employee from the table first.");

                ValidateInputs();
                if (!UiMessage.Confirm("Save changes for " + txtFullName.Text.Trim() + "?"))
                    return;

                DatabaseHelper.ExecuteNonQuery("sp_Employee_Update", BuildParams(false), CommandType.StoredProcedure);

                UiMessage.Info("Employee updated successfully!");
                LoadEmployees();
                ClearForm();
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

        // SOFT DELETE: IsActive = 0 lang, hindi binubura ang record
        private void btnDelete_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireLogin();
                if (_selectedEmpID == null)
                    throw new InvalidUserInputException("Select an employee from the table first.");

                if (!UiMessage.Confirm("Are you sure you want to delete " + txtFullName.Text.Trim() + "?"))
                    return;

                DatabaseHelper.ExecuteNonQuery("sp_Employee_Delete",
                    new Dictionary<string, object> { { "@EmpID", _selectedEmpID } },
                    CommandType.StoredProcedure);

                UiMessage.Info("Employee removed (soft delete).");
                LoadEmployees();
                ClearForm();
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

        // Search button: runs the search right away (with the "No employees found" message).
        private void btnSearch_Click(object sender, EventArgs e)
        {
            _searchTimer.Stop();
            RunSearch(true);
        }

        // showNoResultMessage = false kapag live search (huwag mag-popup habang nagta-type)
        // Searches with sp_Employee_Search (@SearchBy, @Keyword); empty keyword reloads all.
        // Called by: btnSearch_Click, the live-search timer.
        private void RunSearch(bool showNoResultMessage)
        {
            try
            {
                string keyword = txtSearch.Text.Trim();
                if (keyword.Length == 0)
                {
                    LoadEmployees();
                    return;
                }

                DataTable dt = DatabaseHelper.GetTable("sp_Employee_Search",
                    new Dictionary<string, object>
                    {
                        { "@SearchBy", _searchKeys[cmbSearchBy.SelectedIndex] },
                        { "@Keyword", keyword }
                    },
                    CommandType.StoredProcedure);

                BindGrid(dt);

                if (dt.Rows.Count == 0 && showNoResultMessage)
                    UiMessage.Info("No employees found.");
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Show All button: clears the search box and reloads all active employees.
        private void btnShowAll_Click(object sender, EventArgs e)
        {
            try
            {
                _searchTimer.Stop();
                txtSearch.Clear();
                LoadEmployees();
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Clear button: resets the form to "new employee" mode. Calls: ClearForm.
        private void btnClear_Click(object sender, EventArgs e)
        {
            try
            {
                ClearForm();
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Upload Photo button: picks an image (max 2 MB) and shows it. Saved to DB on Add / Update.
        private void btnUploadPhoto_Click(object sender, EventArgs e)
        {
            try
            {
                Session.RequireLogin();

                using (OpenFileDialog ofd = new OpenFileDialog())
                {
                    ofd.Title = "Choose a photo";
                    ofd.Filter = "Image Files|*.jpg;*.jpeg;*.png;*.bmp";

                    if (ofd.ShowDialog() != DialogResult.OK) return;

                    FileInfo fi = new FileInfo(ofd.FileName);
                    if (fi.Length > 2 * 1024 * 1024)
                        throw new InvalidUserInputException("The photo is too large. Maximum size is 2 MB.");

                    byte[] bytes = File.ReadAllBytes(ofd.FileName);
                    SetPhoto(bytes);              // magta-throw dito kung hindi valid image
                    _photoBytes = bytes;
                    _photoChanged = true;
                }
            }
            catch (ArgumentException)
            {
                UiMessage.ShowError(new InvalidUserInputException("The selected file is not a valid image."));
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Click sa row -> ilagay ang data sa mga textbox
        private void dgvEmployees_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            try
            {
                DataRowView drv = dgvEmployees.Rows[e.RowIndex].DataBoundItem as DataRowView;
                if (drv == null) return;
                DataRow r = drv.Row;

                errorProvider1.Clear();
                _selectedEmpID = r["EmpID"].ToString();

                txtEmpID.Text = _selectedEmpID;
                txtFullName.Text = r["FullName"].ToString();
                txtStreet.Text = r["Street"].ToString();
                txtBarangay.Text = r["Barangay"].ToString();
                txtCity.Text = r["City"].ToString();
                txtProvince.Text = r["Province"].ToString();
                dtpDOB.Value = Convert.ToDateTime(r["DOB"]);
                cmbGender.SelectedItem = r["Gender"].ToString();
                txtMobile.Text = r["Mobile"].ToString();
                txtEmail.Text = r["Email"].ToString();
                cmbCivilStatus.SelectedItem = r["CivilStatus"].ToString();
                txtSSS.Text = r["SSS"].ToString();
                txtTIN.Text = r["TIN"].ToString();
                txtGuardianName.Text = r["GuardianName"].ToString();
                txtGuardianRelation.Text = r["GuardianRelation"].ToString();
                txtGuardianContact.Text = r["GuardianContact"].ToString();
                cmbDepartment.SelectedValue = r["DeptCode"].ToString();
                cmbPosition.SelectedValue = r["PosCode"].ToString();
                txtJobTitle.Text = r["JobTitle"].ToString();
                dtpDateHired.Value = Convert.ToDateTime(r["DateHired"]);
                decimal savedSalary = Convert.ToDecimal(r["MonthlySalary"]);
                // Admin: a "Not set" salary is shown as an empty box so it has to be filled in
                if (Session.IsAdmin && savedSalary == SalaryRules.Pending)
                    txtSalary.Clear();
                else
                    txtSalary.Text = savedSalary.ToString("0.00", CultureInfo.InvariantCulture);
                cmbStatus.SelectedIndex = Convert.ToBoolean(r["IsWorking"]) ? 0 : 1;

                // Photo ay hiwalay na kinukuha (mabigat kasi)
                object photo = DatabaseHelper.ExecuteScalar(
                    "SELECT Photo FROM Employees WHERE EmpID = @EmpID",
                    new Dictionary<string, object> { { "@EmpID", _selectedEmpID } });

                _photoBytes = null;
                _photoChanged = false;
                SetPhoto(photo == null || photo == DBNull.Value ? null : (byte[])photo);

                UpdateComputed();
                UpdateButtons();
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // =====================================================================
        //  HELPERS
        // =====================================================================
        // Shows the image bytes in the PictureBox (null = empty). Called by: btnUploadPhoto_Click, dgvEmployees_CellClick, ClearForm.
        private void SetPhoto(byte[] bytes)
        {
            if (picEmployee.Image != null)
            {
                picEmployee.Image.Dispose();
                picEmployee.Image = null;
            }
            if (bytes == null || bytes.Length == 0) return;

            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image img = Image.FromStream(ms))
            {
                picEmployee.Image = new Bitmap(img);   // copy para hindi mag-lock ang stream
            }
        }

        // Empties all inputs, generates a new Employee ID and goes back to "add" mode.
        // Called by: frmEmployee_Load, btnClear_Click, after Add / Update / Delete. Calls: GenerateEmployeeId, UpdateButtons.
        private void ClearForm()
        {
            errorProvider1.Clear();
            _selectedEmpID = null;
            _photoBytes = null;
            _photoChanged = false;

            GenerateEmployeeId();          // susunod na EMP-000X
            txtEmpID.ReadOnly = true;
            txtFullName.Clear();
            txtStreet.Clear();
            txtBarangay.Clear();
            txtCity.Clear();
            txtProvince.Clear();
            dtpDOB.Value = DateTime.Today.AddYears(-25);
            cmbGender.SelectedIndex = -1;
            txtMobile.Clear();
            txtEmail.Clear();
            cmbCivilStatus.SelectedIndex = -1;
            txtSSS.Clear();
            txtTIN.Clear();
            txtGuardianName.Clear();
            txtGuardianRelation.Clear();
            txtGuardianContact.Clear();
            cmbDepartment.SelectedIndex = -1;
            cmbPosition.SelectedIndex = -1;
            txtJobTitle.Clear();
            dtpDateHired.Value = DateTime.Today;
            cmbStatus.SelectedIndex = 0;     // new employees start as Active
            // Staff cannot see or set salaries. The database requires a value above 0,
            // so a placeholder is used until the Admin sets the real salary.
            if (Session.IsAdmin) txtSalary.Clear(); else txtSalary.Text = SalaryRules.Pending.ToString("0.00", CultureInfo.InvariantCulture);
            SetPhoto(null);

            UpdateComputed();
            UpdateButtons();
            dgvEmployees.ClearSelection();
            txtFullName.Focus();
        }

        // Numbers lang
        // KeyPress filter for SSS, TIN, Mobile and Guardian contact.
        private void DigitsOnly_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
                e.Handled = true;
        }

        // Numbers at isang decimal point lang
        // KeyPress filter for Salary.
        private void Decimal_KeyPress(object sender, KeyPressEventArgs e)
        {
            TextBox tb = (TextBox)sender;
            if (char.IsControl(e.KeyChar)) return;
            if (char.IsDigit(e.KeyChar)) return;
            if (e.KeyChar == '.' && !tb.Text.Contains(".")) return;
            e.Handled = true;
        }
    }
}