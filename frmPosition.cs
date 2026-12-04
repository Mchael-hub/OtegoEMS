using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OtegoEMS
{
    public partial class frmPosition : Form
    {
        #region 1. STATE VARIABLES & UI CONTROLS

        // Tracker kung may naka-select na row sa grid (null = Add mode, may value = Edit/Delete mode)
        private string _selectedCode = null;

        // Debounce timer (350ms) para sa live search habang nagta-type ang user
        private readonly Timer _searchTimer = new Timer { Interval = 350 };

        // Whitelist ng SQL column names para safe sa SQL injection ang dynamic search query
        // DEBUG TIP: Dapat tugma ang pagkakasunod-sunod nito sa items ng cmbSearchBy ("Code" -> PosCode, "Name" -> PosName)
        private readonly string[] _searchColumns = { "PosCode", "PosName" };

        // Mga controls na ginagawa via code sa BuildUi() (hindi drag-and-drop sa Designer)
        private TextBox txtPosCode, txtPosName, txtPosDescription, txtSearch;
        private ComboBox cmbSearchBy;
        private Button btnAdd, btnUpdate, btnDelete, btnClear, btnSearch, btnShowAll;
        private DataGridView dgvPositions;
        private ErrorMarker errorProvider1 = new ErrorMarker(); // Red border validation highlight (walang icon)

        #endregion

        #region 2. CONSTRUCTOR & PROGRAMMATIC UI BUILDER (BuildUi)

        public frmPosition()
        {
            InitializeComponent();
            BuildUi();
            Load += frmPosition_Load;
        }

        private void BuildUi()
        {
            Text = "Positions & Sections";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);
            errorProvider1.ContainerControl = this;

            // --- Input Controls ---
            txtPosCode = Ui.Box("txtPosCode", 10);
            txtPosName = Ui.Box("txtPosName", 100);
            txtPosDescription = Ui.Box("txtPosDescription", 255);
            txtPosDescription.Multiline = true;
            txtPosDescription.Height = 60;
            txtSearch = Ui.Box("txtSearch", 100);
            cmbSearchBy = Ui.Combo("cmbSearchBy");

            // --- Action & Search Buttons ---
            btnAdd = Ui.Btn("btnAdd", "Add", 110, 36);
            btnUpdate = Ui.Btn("btnUpdate", "Update", 110, 36);
            btnDelete = Ui.Btn("btnDelete", "Delete", 110, 36);
            btnClear = Ui.Btn("btnClear", "Clear", 110, 36);
            btnSearch = Ui.Btn("btnSearch", "Search", 90, 34);
            btnShowAll = Ui.Btn("btnShowAll", "Show All", 100, 34);

            dgvPositions = new DataGridView { Name = "dgvPositions", Dock = DockStyle.Fill };

            // --- Top Form Card Layout (FlowLayoutPanel) ---
            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = true,
                Padding = new Padding(14, 10, 14, 0)
            };
            flow.Controls.Add(Ui.Field("Code", txtPosCode, 150));

            Panel fName = Ui.Field("Name", txtPosName, 570);
            flow.Controls.Add(fName);
            flow.SetFlowBreak(fName, true); // Pinipilit bumaba sa next row ang Description

            Panel fDesc = Ui.Field("Description", txtPosDescription, 730, 92);
            flow.Controls.Add(fDesc);
            flow.SetFlowBreak(fDesc, true); // Pinipilit bumaba sa next row ang Action Buttons

            flow.Controls.Add(Ui.Row(btnAdd, btnUpdate, btnDelete, btnClear));

            CardPanel pnlDetails = new CardPanel { Name = "pnlDetails", Dock = DockStyle.Top, Height = 230, Padding = new Padding(4) };
            pnlDetails.Controls.Add(flow);

            // --- Bottom Table Card Layout ---
            // DEBUG TIP: Sa WinForms Docking, Fill muna bago Top (ang huling idinagdag ang mapupunta sa pinakaitaas)
            CardPanel gridCard = new CardPanel { Name = "gridCard", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvPositions);
            gridCard.Controls.Add(Ui.SearchBar(cmbSearchBy, txtSearch, btnSearch, btnShowAll));

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };

            Padding = new Padding(16); // Page margin sa paligid ng cards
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
            dgvPositions.CellClick += dgvPositions_CellClick;
        }

        #endregion

        #region 3. FORM LOAD, GRID BINDING & UI STATE

        private void frmPosition_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);
                errorProvider1.BlinkStyle = ErrorBlinkStyle.NeverBlink;

                cmbSearchBy.Items.Clear();
                cmbSearchBy.Items.AddRange(new object[] { "Code", "Name" });
                cmbSearchBy.SelectedIndex = 1; // Default search filter: "Name"

                // Live Search Setup: Maghihintay ng 350ms pagkatapos mag-type bago mag-query sa DB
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

                LoadPositions();
                ClearForm();

                // Role-Based Access: Kapag Staff ang naka-login, itatago ang Add/Update/Delete at ila-lock ang inputs
                // maliban sa cmbSearchBy at txtSearch
                Ui.ApplyViewOnly(this, new Control[] { btnAdd, btnUpdate, btnDelete }, cmbSearchBy, txtSearch);
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        private void LoadPositions()
        {
            // Kinukuha lang ang active records (IsActive = 1; ang soft-deleted ay IsActive = 0)
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT PosCode, PosName, Description FROM Positions WHERE IsActive = 1 ORDER BY PosCode");
            BindGrid(dt);
        }

        private void BindGrid(DataTable dt)
        {
            dgvPositions.DataSource = dt;
            dgvPositions.Columns["PosCode"].HeaderText = "Code";
            dgvPositions.Columns["PosName"].HeaderText = "Name";
            Theme.FitColumns(dgvPositions);
            dgvPositions.ClearSelection();
        }

        // Pinagpapalit ang enabled state ng buttons base sa kung Add Mode (_selectedCode == null) o Edit Mode
        private void UpdateButtons()
        {
            bool admin = Session.IsAdmin; // Admin lang ang pwedeng mag-manage ng departments / positions
            bool hasSelection = _selectedCode != null;

            btnAdd.Enabled = admin && !hasSelection;
            btnUpdate.Enabled = admin && hasSelection;
            btnDelete.Enabled = admin && hasSelection;
        }

        #endregion

        #region 4. VALIDATION & PARAMETER BUILDER

        private void ValidateInputs()
        {
            errorProvider1.Clear();
            List<string> errors = new List<string>();
            Control firstInvalid = null;

            // 1. Position Code: Required, letters/numbers/hyphen lang, max 10 characters
            string code = txtPosCode.Text.Trim();
            if (code.Length == 0 || !Regex.IsMatch(code, @"^[A-Za-z0-9\-]{1,10}$"))
            {
                if (firstInvalid == null) firstInvalid = txtPosCode;
                errorProvider1.SetError(txtPosCode, "Code is required (letters/numbers only, max 10).");
                errors.Add("Position code is required (letters/numbers only, max 10).");
            }

            // 2. Position Name: Required
            if (string.IsNullOrWhiteSpace(txtPosName.Text))
            {
                if (firstInvalid == null) firstInvalid = txtPosName;
                errorProvider1.SetError(txtPosName, "Name is required.");
                errors.Add("Position name is required.");
            }

            // Kapag may error, i-focus ang unang mali at mag-throw ng InvalidUserInputException
            if (errors.Count > 0)
            {
                if (firstInvalid != null) firstInvalid.Focus();

                if (errors.Count == 1)
                    throw new InvalidUserInputException(errors[0]);

                throw new InvalidUserInputException("Some information is missing or invalid." + Environment.NewLine + "Please review the fields highlighted in red.");
            }
        }

        // Binubuo ang SQL parameters para sa sp_Position_Insert at sp_Position_Update
        private Dictionary<string, object> BuildParams(string code)
        {
            return new Dictionary<string, object>
            {
                { "@PosCode", code },
                { "@PosName", txtPosName.Text.Trim() },
                { "@Description", string.IsNullOrWhiteSpace(txtPosDescription.Text) ? null : txtPosDescription.Text.Trim() }
            };
        }

        #endregion

        #region 5. CRUD BUTTON HANDLERS (Add, Update, Delete)

        private void btnAdd_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireAdmin();
                ValidateInputs();

                // DEBUG TIP: Naka-ToUpper() ang PosCode pag sinave sa sp_Position_Insert
                DatabaseHelper.ExecuteNonQuery("sp_Position_Insert",
                    BuildParams(txtPosCode.Text.Trim().ToUpper()), CommandType.StoredProcedure);

                UiMessage.Info("Position added successfully!");
                LoadPositions();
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
                    throw new InvalidUserInputException("Select a position from the table first.");

                ValidateInputs();
                DatabaseHelper.ExecuteNonQuery("sp_Position_Update",
                    BuildParams(_selectedCode), CommandType.StoredProcedure);

                UiMessage.Info("Position updated successfully!");
                LoadPositions();
                ClearForm();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
            finally { Cursor = Cursors.Default; }
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                Session.RequireAdmin();
                if (_selectedCode == null)
                    throw new InvalidUserInputException("Select a position from the table first.");

                if (!UiMessage.Confirm("Are you sure you want to delete the position " + txtPosName.Text.Trim() + "?"))
                    return;

                // Soft delete lang ang ginagawa ng sp_Position_Delete (IsActive = 0) para hindi masira ang historical records
                DatabaseHelper.ExecuteNonQuery("sp_Position_Delete",
                    new Dictionary<string, object> { { "@PosCode", _selectedCode } },
                    CommandType.StoredProcedure);

                UiMessage.Info("Position removed (soft delete).");
                LoadPositions();
                ClearForm();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
            finally { Cursor = Cursors.Default; }
        }

        #endregion

        #region 6. SEARCH, GRID SELECTION & FORM RESET

        private void btnSearch_Click(object sender, EventArgs e)
        {
            _searchTimer.Stop();
            RunSearch(true); // true = magpakita ng "No positions found" popup kung walang resulta
        }

        private void RunSearch(bool showNoResultMessage)
        {
            try
            {
                string keyword = txtSearch.Text.Trim();
                if (keyword.Length == 0)
                {
                    LoadPositions();
                    return;
                }

                // Kinukuha ang safe column name mula sa _searchColumns array gamit ang SelectedIndex
                string column = _searchColumns[cmbSearchBy.SelectedIndex];
                string sql = "SELECT PosCode, PosName, Description FROM Positions " +
                             "WHERE IsActive = 1 AND " + column + " LIKE @Keyword ORDER BY PosCode";

                DataTable dt = DatabaseHelper.GetTable(sql,
                    new Dictionary<string, object> { { "@Keyword", "%" + keyword + "%" } });
                BindGrid(dt);

                if (dt.Rows.Count == 0 && showNoResultMessage)
                    UiMessage.Info("No positions found.");
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        private void btnShowAll_Click(object sender, EventArgs e)
        {
            try
            {
                _searchTimer.Stop();
                txtSearch.Clear();
                LoadPositions();
            }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            ClearForm();
        }

        private void dgvPositions_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            // Ignored kapag column header ang na-click (RowIndex == -1)
            if (e.RowIndex < 0) return;

            DataGridViewRow row = dgvPositions.Rows[e.RowIndex];
            errorProvider1.Clear();
            _selectedCode = row.Cells["PosCode"].Value.ToString();

            // Nila-lock ang txtPosCode (ReadOnly = true) dahil Primary Key ito at hindi dapat palitan pag nag-u-update
            txtPosCode.Text = _selectedCode;
            txtPosCode.ReadOnly = true;
            txtPosName.Text = row.Cells["PosName"].Value.ToString();
            txtPosDescription.Text = row.Cells["Description"].Value.ToString();

            UpdateButtons();
        }

        // Ibabalik sa malinis na Add Mode ang form
        private void ClearForm()
        {
            errorProvider1.Clear();
            _selectedCode = null;
            txtPosCode.ReadOnly = false;
            txtPosCode.Clear();
            txtPosName.Clear();
            txtPosDescription.Clear();

            UpdateButtons();
            dgvPositions.ClearSelection();
            txtPosCode.Focus();
        }

        #endregion
    }
}