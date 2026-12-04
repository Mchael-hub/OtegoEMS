using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OtegoEMS
{
    public partial class frmDepartment : Form
    {
        #region 1. STATE VARIABLES & UI CONTROLS

        // Kapag null = Add Mode (pwedeng mag-type ng bagong DeptCode).
        // Kapag may laman = Edit/Delete Mode (naka-lock ang DeptCode).
        private string _selectedCode = null;

        // Debounce timer (350ms) para sa live search habang nagta-type
        private readonly Timer _searchTimer = new Timer { Interval = 350 };

        // Whitelist ng database column names para sa search (safe laban sa SQL injection)
        private readonly string[] _searchColumns = { "DeptCode", "DeptName", "Location" };

        // --- Mga Controls (ginagawa via code sa BuildUi, hindi sa Designer) ---
        private TextBox txtDeptCode, txtDeptName, txtDeptDescription, txtDeptLocation, txtSearch;
        private ComboBox cmbSearchBy;
        private Button btnAdd, btnUpdate, btnDelete, btnClear, btnSearch, btnShowAll;
        private DataGridView dgvDepartments;
        private ErrorMarker errorProvider1 = new ErrorMarker(); // Red field highlight (no icons)

        #endregion

        #region 2. CONSTRUCTOR & PROGRAMMATIC UI BUILDER (BuildUi)

        public frmDepartment()
        {
            InitializeComponent();
            BuildUi();
            Load += frmDepartment_Load;
        }

        private void BuildUi()
        {
            Text = "Departments";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);
            errorProvider1.ContainerControl = this;

            // --- Input Controls ---
            txtDeptCode = Ui.Box("txtDeptCode", 10);
            txtDeptName = Ui.Box("txtDeptName", 100);
            txtDeptLocation = Ui.Box("txtDeptLocation", 150);
            txtDeptDescription = Ui.Box("txtDeptDescription", 255);
            txtDeptDescription.Multiline = true;
            txtDeptDescription.Height = 60;
            txtSearch = Ui.Box("txtSearch", 100);
            cmbSearchBy = Ui.Combo("cmbSearchBy");

            // --- Action & Search Buttons ---
            btnAdd = Ui.Btn("btnAdd", "Add", 110, 36);
            btnUpdate = Ui.Btn("btnUpdate", "Update", 110, 36);
            btnDelete = Ui.Btn("btnDelete", "Delete", 110, 36);
            btnClear = Ui.Btn("btnClear", "Clear", 110, 36);
            btnSearch = Ui.Btn("btnSearch", "Search", 90, 34);
            btnShowAll = Ui.Btn("btnShowAll", "Show All", 100, 34);

            dgvDepartments = new DataGridView { Name = "dgvDepartments", Dock = DockStyle.Fill };

            // --- TOP CARD: Department Details Form ---
            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = true,
                Padding = new Padding(14, 10, 14, 0)
            };
            flow.Controls.Add(Ui.Field("Code", txtDeptCode, 150));
            flow.Controls.Add(Ui.Field("Name", txtDeptName, 280));
            flow.Controls.Add(Ui.Field("Location", txtDeptLocation, 280));

            Panel fDesc = Ui.Field("Description", txtDeptDescription, 730, 92);
            flow.Controls.Add(fDesc);
            flow.SetFlowBreak(fDesc, true); // Pinipilit bumaba sa next row ang action buttons
            flow.Controls.Add(Ui.Row(btnAdd, btnUpdate, btnDelete, btnClear));

            CardPanel pnlDetails = new CardPanel { Name = "pnlDetails", Dock = DockStyle.Top, Height = 230, Padding = new Padding(4) };
            pnlDetails.Controls.Add(flow);

            // --- BOTTOM CARD: Search Bar & Departments DataGridView ---
            // DEBUG TIP: Sa Docking, Fill muna (gridCard), saka Top (gap -> pnlDetails)
            CardPanel gridCard = new CardPanel { Name = "gridCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvDepartments);
            gridCard.Controls.Add(Ui.SearchBar(cmbSearchBy, txtSearch, btnSearch, btnShowAll));

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };

            Padding = new Padding(16); // Page margin around the cards
            Controls.Add(gridCard);
            Controls.Add(gap);
            Controls.Add(pnlDetails);

            // --- Event Subscriptions ---
            btnAdd.Click += btnAdd_Click;
            btnUpdate.Click += btnUpdate_Click;
            btnDelete.Click += btnDelete_Click;
            btnClear.Click += btnClear_Click;
            btnSearch.Click += btnSearch_Click;
            btnShowAll.Click += btnShowAll_Click;
            dgvDepartments.CellClick += dgvDepartments_CellClick;
        }

        #endregion

        #region 3. FORM LOAD, DATAGRIDVIEW & ROLE STATES

        private void frmDepartment_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);
                errorProvider1.BlinkStyle = ErrorBlinkStyle.NeverBlink;

                cmbSearchBy.Items.Clear();
                cmbSearchBy.Items.AddRange(new object[] { "Code", "Name", "Location" });
                cmbSearchBy.SelectedIndex = 1; // Default search filter: "Name"

                // Live Search Setup (350ms delay)
                _searchTimer.Tick += (s, ev) => { _searchTimer.Stop(); RunSearch(false); };
                txtSearch.TextChanged += (s, ev) => { _searchTimer.Stop(); _searchTimer.Start(); };
                cmbSearchBy.SelectedIndexChanged += (s, ev) =>
                {
                    if (txtSearch.Text.Trim().Length > 0)
                    {
                        _searchTimer.Stop();
                        _searchTimer.Start();
                    }
                };
                FormClosed += (s, ev) => _searchTimer.Dispose();

                LoadDepartments();
                ClearForm();

                // Role restriction: kapag Staff ang naka-login, view & search lang ang pwede
                Ui.ApplyViewOnly(this, new Control[] { btnAdd, btnUpdate, btnDelete }, cmbSearchBy, txtSearch);
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        private void LoadDepartments()
        {
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT DeptCode, DeptName, Description, Location FROM Departments WHERE IsActive = 1 ORDER BY DeptCode");
            BindGrid(dt);
        }

        private void BindGrid(DataTable dt)
        {
            dgvDepartments.DataSource = dt;
            dgvDepartments.Columns["DeptCode"].HeaderText = "Code";
            dgvDepartments.Columns["DeptName"].HeaderText = "Name";
            Theme.FitColumns(dgvDepartments);
            dgvDepartments.ClearSelection();
        }

        private void UpdateButtons()
        {
            bool admin = Session.IsAdmin; // Admin lang ang pwedeng mag-manage ng departments
            bool hasSelection = _selectedCode != null;

            btnAdd.Enabled = admin && !hasSelection;
            btnUpdate.Enabled = admin && hasSelection;
            btnDelete.Enabled = admin && hasSelection;
        }

        #endregion

        #region 4. VALIDATION & STORED PROCEDURE PARAMETERS

        private void ValidateInputs()
        {
            errorProvider1.Clear();
            List<string> errors = new List<string>();
            Control firstInvalid = null;

            // Code validation: alphanumeric + hyphen lang, max 10 characters (e.g., IT, HR, FIN-01)
            string code = txtDeptCode.Text.Trim();
            if (code.Length == 0 || !Regex.IsMatch(code, @"^[A-Za-z0-9\-]{1,10}$"))
            {
                if (firstInvalid == null) firstInvalid = txtDeptCode;
                errorProvider1.SetError(txtDeptCode, "Code is required (letters/numbers only, max 10).");
                errors.Add("Department code is required (letters/numbers only, max 10).");
            }

            if (string.IsNullOrWhiteSpace(txtDeptName.Text))
            {
                if (firstInvalid == null) firstInvalid = txtDeptName;
                errorProvider1.SetError(txtDeptName, "Name is required.");
                errors.Add("Department name is required.");
            }

            if (string.IsNullOrWhiteSpace(txtDeptLocation.Text))
            {
                if (firstInvalid == null) firstInvalid = txtDeptLocation;
                errorProvider1.SetError(txtDeptLocation, "Location is required.");
                errors.Add("Location is required.");
            }

            if (errors.Count > 0)
            {
                if (firstInvalid != null) firstInvalid.Focus();

                if (errors.Count == 1)
                    throw new InvalidUserInputException(errors[0]);

                throw new InvalidUserInputException("Some information is missing or invalid." + Environment.NewLine + "Please review the fields highlighted in red.");
            }
        }

        private Dictionary<string, object> BuildParams(string code)
        {
            return new Dictionary<string, object>
            {
                { "@DeptCode", code },
                { "@DeptName", txtDeptName.Text.Trim() },
                { "@Description", string.IsNullOrWhiteSpace(txtDeptDescription.Text) ? null : txtDeptDescription.Text.Trim() },
                { "@Location", txtDeptLocation.Text.Trim() }
            };
        }

        #endregion

        #region 5. CRUD HANDLERS, SEARCH & FORM RESET

        private void btnAdd_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireAdmin();
                ValidateInputs();

                // Automatic na naka-UPPERCASE ang DeptCode bago i-save sa database
                DatabaseHelper.ExecuteNonQuery("sp_Department_Insert",
                    BuildParams(txtDeptCode.Text.Trim().ToUpper()), CommandType.StoredProcedure);

                UiMessage.Info("Department added successfully!");
                LoadDepartments();
                ClearForm();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
            finally { Cursor = Cursors.Default; }
        }

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireAdmin();
                if (_selectedCode == null)
                    throw new InvalidUserInputException("Select a department from the table first.");

                ValidateInputs();
                DatabaseHelper.ExecuteNonQuery("sp_Department_Update",
                    BuildParams(_selectedCode), CommandType.StoredProcedure);

                UiMessage.Info("Department updated successfully!");
                LoadDepartments();
                ClearForm();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
            finally { Cursor = Cursors.Default; }
        }

        // SOFT DELETE: IsActive = 0 lang ang ginagawa ng sp_Department_Delete
        private void btnDelete_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireAdmin();
                if (_selectedCode == null)
                    throw new InvalidUserInputException("Select a department from the table first.");

                if (!UiMessage.Confirm("Are you sure you want to delete the department " + txtDeptName.Text.Trim() + "?"))
                    return;

                // DEBUG TIP: Kung mag-error dito sa SQL, ibig sabihin may active employees pa na naka-assign sa department na ito
                DatabaseHelper.ExecuteNonQuery("sp_Department_Delete",
                    new Dictionary<string, object> { { "@DeptCode", _selectedCode } },
                    CommandType.StoredProcedure);

                UiMessage.Info("Department removed (soft delete).");
                LoadDepartments();
                ClearForm();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
            finally { Cursor = Cursors.Default; }
        }

        private void btnSearch_Click(object sender, EventArgs e)
        {
            _searchTimer.Stop();
            RunSearch(true);
        }

        private void RunSearch(bool showNoResultMessage)
        {
            try
            {
                string keyword = txtSearch.Text.Trim();
                if (keyword.Length == 0)
                {
                    LoadDepartments();
                    return;
                }

                // Safe dynamic column lookup gamit ang _searchColumns whitelist
                string column = _searchColumns[cmbSearchBy.SelectedIndex];
                string sql = "SELECT DeptCode, DeptName, Description, Location FROM Departments " +
                             "WHERE IsActive = 1 AND " + column + " LIKE @Keyword ORDER BY DeptCode";

                DataTable dt = DatabaseHelper.GetTable(sql,
                    new Dictionary<string, object> { { "@Keyword", "%" + keyword + "%" } });
                BindGrid(dt);

                if (dt.Rows.Count == 0 && showNoResultMessage)
                    UiMessage.Info("No departments found.");
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        private void btnShowAll_Click(object sender, EventArgs e)
        {
            try
            {
                _searchTimer.Stop();
                txtSearch.Clear();
                LoadDepartments();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearForm();
        }

        // Pinupuno ang top form kapag nag-click ng row sa DataGridView at ni-lo-lock ang DeptCode (Primary Key)
        private void dgvDepartments_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dgvDepartments.Rows[e.RowIndex];
            errorProvider1.Clear();
            _selectedCode = row.Cells["DeptCode"].Value.ToString();

            txtDeptCode.Text = _selectedCode;
            txtDeptCode.ReadOnly = true; // Hindi pwedeng palitan ang Primary Key habang nag-e-edit
            txtDeptName.Text = row.Cells["DeptName"].Value.ToString();
            txtDeptDescription.Text = row.Cells["Description"].Value.ToString();
            txtDeptLocation.Text = row.Cells["Location"].Value.ToString();

            UpdateButtons();
        }

        private void ClearForm()
        {
            errorProvider1.Clear();
            _selectedCode = null;
            txtDeptCode.ReadOnly = false;
            txtDeptCode.Clear();
            txtDeptName.Clear();
            txtDeptDescription.Clear();
            txtDeptLocation.Clear();

            UpdateButtons();
            dgvDepartments.ClearSelection();
            txtDeptCode.Focus();
        }

        #endregion
    }
}