using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// ===== FILE: 24_frmAdmin.cs =====
// Admin page: manage user accounts (add / update / reset password) and back up / restore the database.
// Also holds frmChangePassword (small dialog opened from the sidebar).
// DB: vw_Users, AuditLog, sp_User_Add, sp_User_Update, sp_User_ResetPassword, sp_User_ChangePassword.

namespace OtegoEMS
{
    // Create a BLANK Form named frmAdmin, then paste this whole file over it.
    // Admin only: user accounts and database backup / restore.
    // The class frmChangePassword (bottom of this file) is opened by the Admin only (click the name at the bottom of the sidebar).
    /// <summary>Admin-only page: User accounts view and Backup/Restore view (switched by cmbView).</summary>
    public partial class frmAdmin : Form
    {
        // ---- Controls (page switcher) ----
        private ComboBox cmbView, cmbRole;
        private Panel pnlUsers, pnlBackup;
        private readonly FormCheck _check = new FormCheck();

        // users
        private TextBox txtUsername, txtFullName, txtPassword, txtConfirm;
        private CheckBox chkActive;
        private Button btnAddUser, btnUpdateUser, btnResetPwd, btnClearUser;
        private DataGridView dgvUsers;
        private Label lblUsersInfo;
        private int _selectedUserId;

        // backup / restore
        private Button btnBackup, btnRestore;
        private Label lblLastBackup;

        // =====================================================================
        //  CONSTRUCTOR
        // =====================================================================
        // Builds the UI in code, then hooks the Load event.
        public frmAdmin()
        {
            InitializeComponent();
            BuildUi();
            Load += frmAdmin_Load;
        }

        // =====================================================================
        //  UI
        // =====================================================================
        // Builds the top bar (view switcher) and the host panel that holds both pages.
        // Called by: constructor. Calls: BuildUsersPage, BuildBackupPage.
        private void BuildUi()
        {
            Text = "Administration";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1030, 700);

            cmbView = Ui.Combo("cmbView");
            cmbView.Width = 230;
            cmbView.Location = new Point(14, 18);
            Label hint = new Label
            {
                Text = "Only the Admin can see this page.",
                AutoSize = true,
                Location = new Point(262, 24),
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            // Dock order: the Fill panel is added first, then the Top items (last added = very top).
            CardPanel pnlTop = new CardPanel { Name = "pnlTop", Dock = DockStyle.Top, Height = 68 };
            pnlTop.Controls.Add(cmbView);
            pnlTop.Controls.Add(hint);

            Panel gapTop = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            Panel host = new Panel { Name = "pnlHost", Dock = DockStyle.Fill, Tag = "bg" };
            BuildUsersPage();
            BuildBackupPage();
            host.Controls.Add(pnlUsers);
            host.Controls.Add(pnlBackup);

            Padding = new Padding(16);
            Controls.Add(host);
            Controls.Add(gapTop);
            Controls.Add(pnlTop);

            cmbView.SelectedIndexChanged += (s, e) => ShowView();
        }

        // Builds the User accounts page: input form (top) and users grid (fill).
        // Called by: BuildUi.
        private void BuildUsersPage()
        {
            pnlUsers = new Panel { Name = "pnlUsers", Dock = DockStyle.Fill, Tag = "bg" };

            txtUsername = Ui.Box("txtUsername", 50);
            txtFullName = Ui.Box("txtFullName", 100);
            cmbRole = Ui.Combo("cmbRole");
            txtPassword = Ui.Box("txtPassword", 100);
            txtPassword.UseSystemPasswordChar = true;
            txtConfirm = Ui.Box("txtConfirm", 100);
            txtConfirm.UseSystemPasswordChar = true;
            chkActive = new CheckBox { Name = "chkActive", Text = "Account is active", Checked = true, AutoSize = true, Font = Theme.Body(10f) };

            btnAddUser = Ui.Btn("btnAddUser", "Add user", 120, 36);
            btnUpdateUser = Ui.Btn("btnUpdateUser", "Update", 110, 36);
            btnResetPwd = Ui.Btn("btnResetPwd", "Reset password", 160, 36);
            ((ModernButton)btnResetPwd).Kind = ButtonKind.Outline;
            btnClearUser = Ui.Btn("btnClearUser", "Clear", 110, 36);

            FlowLayoutPanel flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Padding = new Padding(14, 10, 14, 0) };
            flow.Controls.Add(Ui.Field("Username", txtUsername, 220));
            flow.Controls.Add(Ui.Field("Full name", txtFullName, 320));
            Panel fRole = Ui.Field("Role", cmbRole, 170);
            flow.Controls.Add(fRole);
            flow.SetFlowBreak(fRole, true);
            flow.Controls.Add(Ui.Field("Password (new or reset)", txtPassword, 260));
            flow.Controls.Add(Ui.Field("Confirm password", txtConfirm, 260));
            Panel fActive = Ui.Field("Account", chkActive, 200);
            flow.Controls.Add(fActive);
            flow.SetFlowBreak(fActive, true);
            flow.Controls.Add(Ui.Row(btnAddUser, btnUpdateUser, btnResetPwd, btnClearUser));

            CardPanel formCard = new CardPanel { Name = "userForm", Dock = DockStyle.Top, Height = 230, Padding = new Padding(4) };
            formCard.Controls.Add(flow);

            dgvUsers = new DataGridView { Name = "dgvUsers", Dock = DockStyle.Fill };
            lblUsersInfo = new Label { Dock = DockStyle.Bottom, Height = 34, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            CardPanel gridCard = new CardPanel { Name = "userGrid", Dock = DockStyle.Fill, Padding = new Padding(14) };
            gridCard.Controls.Add(dgvUsers);
            gridCard.Controls.Add(lblUsersInfo);

            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlUsers.Controls.Add(gridCard);
            pnlUsers.Controls.Add(gap);
            pnlUsers.Controls.Add(formCard);

            // Button events. Guard() catches errors and shows them as a message.
            btnAddUser.Click += (s, e) => Guard(AddUser);
            btnUpdateUser.Click += (s, e) => Guard(UpdateUser);
            btnResetPwd.Click += (s, e) => Guard(ResetPassword);
            btnClearUser.Click += (s, e) => ClearUserForm(true);
            // Clicking a grid row copies that user into the form.
            dgvUsers.CellClick += (s, e) => { if (e.RowIndex >= 0) Guard(FillUserForm); };
            // Disabled accounts are shown in gray text.
            dgvUsers.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || dgvUsers.Columns[e.ColumnIndex].Name != "Status") return;
                if (Convert.ToString(e.Value) == "Disabled") e.CellStyle.ForeColor = Color.FromArgb(148, 163, 184);
            };
        }

        // Builds the Backup and Restore page (two cards). Hidden until selected in cmbView.
        // Called by: BuildUi.
        private void BuildBackupPage()
        {
            pnlBackup = new Panel { Name = "pnlBackup", Dock = DockStyle.Fill, Tag = "bg", Visible = false };

            // ---- backup card
            Label t1 = new Label { Text = "Back up the database", AutoSize = true, Location = new Point(20, 16), Font = Theme.Heading(12f), ForeColor = Theme.Navy, Tag = "caption" };
            Label d1 = new Label
            {
                Text = "Saves a copy of ALL data (employees, payroll, attendance, users) to a .bak file." + Environment.NewLine +
                       "Back up regularly and keep a copy on another drive. The file is saved on the SQL Server computer.",
                AutoSize = false,
                Size = new Size(780, 56),
                Location = new Point(20, 46),
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            btnBackup = Ui.Btn("btnBackup", "Back up now", 170, 38);
            btnBackup.Location = new Point(20, 112);
            lblLastBackup = new Label { AutoSize = true, Location = new Point(206, 121), Tag = "caption", ForeColor = Theme.Muted, Text = "" };
            CardPanel backupCard = new CardPanel { Name = "backupCard", Dock = DockStyle.Top, Height = 176 };
            backupCard.Controls.Add(t1);
            backupCard.Controls.Add(d1);
            backupCard.Controls.Add(btnBackup);
            backupCard.Controls.Add(lblLastBackup);

            // ---- restore card
            Label t2 = new Label { Text = "Restore from a backup", AutoSize = true, Location = new Point(20, 16), Font = Theme.Heading(12f), ForeColor = Theme.Navy, Tag = "caption" };
            Label d2 = new Label
            {
                Text = "Replaces the CURRENT data with the data inside a backup file. Everything entered after that backup will be lost." +
                       Environment.NewLine + "Everyone must be signed out of other computers first. The application closes after the restore; open it again.",
                AutoSize = false,
                Size = new Size(780, 56),
                Location = new Point(20, 46),
                Tag = "caption",
                ForeColor = Theme.Muted
            };
            btnRestore = Ui.Btn("btnRestore", "Restore from file...", 200, 38);
            ((ModernButton)btnRestore).Kind = ButtonKind.Danger;
            btnRestore.Location = new Point(20, 112);
            CardPanel restoreCard = new CardPanel { Name = "restoreCard", Dock = DockStyle.Top, Height = 176 };
            restoreCard.Controls.Add(t2);
            restoreCard.Controls.Add(d2);
            restoreCard.Controls.Add(btnRestore);

            // Dock order: later Controls.Add = higher position.
            Panel gap = new Panel { Dock = DockStyle.Top, Height = 14, Tag = "bg" };
            pnlBackup.Controls.Add(restoreCard);       // added first = lowest
            pnlBackup.Controls.Add(gap);
            pnlBackup.Controls.Add(backupCard);        // added last = top

            btnBackup.Click += (s, e) => Guard(BackupNow);
            btnRestore.Click += (s, e) => Guard(RestoreNow);
        }

        // =====================================================================
        //  LOAD
        // =====================================================================
        // Runs when the form opens. Non-admins only see a message; admins get the role/view lists.
        private void frmAdmin_Load(object sender, EventArgs e)
        {
            try
            {
                Theme.Apply(this);

                // Extra safety: the sidebar already hides this page from Staff.
                if (!Session.IsAdmin)
                {
                    Controls.Clear();
                    Controls.Add(new Label
                    {
                        Text = "Only an Admin can open this page.",
                        Dock = DockStyle.Fill,
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font = Theme.Heading(12f),
                        ForeColor = Theme.Muted
                    });
                    return;
                }

                Color back = Color.FromArgb(191, 219, 254);
                dgvUsers.DefaultCellStyle.SelectionBackColor = back;
                dgvUsers.DefaultCellStyle.SelectionForeColor = Theme.Navy;
                dgvUsers.AlternatingRowsDefaultCellStyle.SelectionBackColor = back;
                dgvUsers.AlternatingRowsDefaultCellStyle.SelectionForeColor = Theme.Navy;

                cmbRole.Items.AddRange(new object[] { "Admin", "Staff" });
                cmbView.Items.AddRange(new object[] { "User accounts", "Backup and restore" });
                cmbView.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }

        // Shows the Users or Backup page depending on cmbView. Called by: cmbView.SelectedIndexChanged.
        // Calls: LoadUsers or ShowLastBackup.
        private void ShowView()
        {
            bool users = cmbView.SelectedIndex <= 0;
            pnlUsers.Visible = users;
            pnlBackup.Visible = !users;
            if (users) Guard(LoadUsers);
            else Guard(ShowLastBackup);
        }

        // Runs an action and shows any error in a message box instead of crashing.
        private void Guard(Action a)
        {
            try { a(); }
            catch (Exception ex) { UiMessage.ShowError(ex); }
        }

        // Throws if the current user is not Admin. Called at the start of every action in this page.
        private static void RequireAdminOnly()
        {
            if (!Session.IsAdmin)
                throw new InvalidUserInputException("Only an Admin can use this page.");
        }

        // =====================================================================
        //  USER ACCOUNTS
        // =====================================================================
        // Loads all accounts into dgvUsers. View: dbo.vw_Users.
        // Called by: ShowView, AddUser, UpdateUser.
        private void LoadUsers()
        {
            RequireAdminOnly();
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT UserID, Username, FullName, Role, IsActive, " +
                "CASE WHEN IsActive = 1 THEN N'Active' ELSE N'Disabled' END AS Status, LastLogin, DateAdded " +
                "FROM dbo.vw_Users ORDER BY Username");

            dgvUsers.DataSource = dt;
            dgvUsers.Columns["UserID"].Visible = false;
            dgvUsers.Columns["IsActive"].Visible = false;
            dgvUsers.Columns["FullName"].HeaderText = "Full name";
            dgvUsers.Columns["LastLogin"].HeaderText = "Last sign-in";
            dgvUsers.Columns["DateAdded"].HeaderText = "Created";
            dgvUsers.Columns["LastLogin"].DefaultCellStyle.Format = "MM/dd/yyyy hh:mm tt";
            dgvUsers.Columns["DateAdded"].DefaultCellStyle.Format = "MM/dd/yyyy";
            Theme.FitColumns(dgvUsers);
            dgvUsers.ClearSelection();

            lblUsersInfo.Text = "Accounts: " + dt.Rows.Count;
        }

        // Copies the selected grid row into the form fields (edit mode: _selectedUserId != 0).
        // Called by: dgvUsers.CellClick.
        private void FillUserForm()
        {
            DataGridViewRow gr = dgvUsers.CurrentRow;
            DataRowView v = gr == null ? null : gr.DataBoundItem as DataRowView;
            if (v == null) return;

            _selectedUserId = Convert.ToInt32(v.Row["UserID"]);
            txtUsername.Text = Convert.ToString(v.Row["Username"]);
            txtUsername.ReadOnly = true;                 // the username cannot be changed
            txtFullName.Text = Convert.ToString(v.Row["FullName"]);
            cmbRole.SelectedItem = Convert.ToString(v.Row["Role"]);
            chkActive.Checked = Convert.ToBoolean(v.Row["IsActive"]);
            txtPassword.Clear();
            txtConfirm.Clear();
            _check.Reset();
        }

        // Resets the form to "new user" mode (_selectedUserId = 0).
        private void ClearUserForm(bool clearSelection)
        {
            _selectedUserId = 0;
            txtUsername.ReadOnly = false;
            txtUsername.Clear();
            txtFullName.Clear();
            cmbRole.SelectedIndex = -1;
            txtPassword.Clear();
            txtConfirm.Clear();
            chkActive.Checked = true;
            _check.Reset();
            if (clearSelection) dgvUsers.ClearSelection();
        }

        // Validates the password and the confirm box using PasswordRules.Check.
        private void CheckPasswordFields()
        {
            string err = PasswordRules.Check(txtPassword.Text);
            _check.Fail(txtPassword, err != null, err ?? "");
            _check.Fail(txtConfirm, err == null && txtConfirm.Text != txtPassword.Text, "The passwords do not match.");
        }

        // Adds a new user. Calls: sp_User_Add (the password is hashed here, never sent as plain text).
        // Called by: btnAddUser.Click.
        private void AddUser()
        {
            RequireAdminOnly();
            if (_selectedUserId != 0)
                throw new InvalidUserInputException("Click Clear first to add a new user.");

            _check.Reset();
            // Username rule: 3 to 50 letters, numbers, dot or underscore.
            _check.Fail(txtUsername, !Regex.IsMatch(txtUsername.Text.Trim(), @"^[A-Za-z0-9._]{3,50}$"),
                        "Username must be 3 to 50 letters, numbers, dots or underscores.");
            _check.Fail(txtFullName, string.IsNullOrWhiteSpace(txtFullName.Text), "Full name is required.");
            _check.Fail(cmbRole, cmbRole.SelectedIndex < 0, "Please select a role.");
            CheckPasswordFields();
            _check.Throw();

            DatabaseHelper.ExecuteNonQuery("dbo.sp_User_Add", new Dictionary<string, object>
            {
                { "@Username", txtUsername.Text.Trim() },
                { "@FullName", txtFullName.Text.Trim() },
                { "@Role", cmbRole.Text },
                { "@PasswordHash", SecurityHelper.HashPassword(txtPassword.Text) }
            }, CommandType.StoredProcedure);

            ClearUserForm(false);
            LoadUsers();
            UiMessage.Info("User added. Give the username and password to the person; they can change it after signing in.");
        }

        // Updates full name, role and active flag only (username and password are not changed here).
        // Calls: sp_User_Update. Called by: btnUpdateUser.Click.
        private void UpdateUser()
        {
            RequireAdminOnly();
            if (_selectedUserId == 0)
                throw new InvalidUserInputException("Select a user in the table first.");

            _check.Reset();
            _check.Fail(txtFullName, string.IsNullOrWhiteSpace(txtFullName.Text), "Full name is required.");
            _check.Fail(cmbRole, cmbRole.SelectedIndex < 0, "Please select a role.");
            _check.Throw();

            DatabaseHelper.ExecuteNonQuery("dbo.sp_User_Update", new Dictionary<string, object>
            {
                { "@UserID", _selectedUserId },
                { "@FullName", txtFullName.Text.Trim() },
                { "@Role", cmbRole.Text },
                { "@IsActive", chkActive.Checked }
            }, CommandType.StoredProcedure);

            ClearUserForm(false);
            LoadUsers();
            UiMessage.Info("User updated.");
        }

        // Admin sets a new password for the selected user. Calls: sp_User_ResetPassword.
        // Called by: btnResetPwd.Click.
        private void ResetPassword()
        {
            RequireAdminOnly();
            if (_selectedUserId == 0)
                throw new InvalidUserInputException("Select a user in the table first.");

            _check.Reset();
            CheckPasswordFields();
            _check.Throw();

            if (!UiMessage.Confirm("Set a new password for " + txtUsername.Text + "?")) return;

            DatabaseHelper.ExecuteNonQuery("dbo.sp_User_ResetPassword", new Dictionary<string, object>
            {
                { "@UserID", _selectedUserId },
                { "@PasswordHash", SecurityHelper.HashPassword(txtPassword.Text) }
            }, CommandType.StoredProcedure);

            txtPassword.Clear();
            txtConfirm.Clear();
            UiMessage.Info("Password changed.");
        }

        // =====================================================================
        //  BACKUP AND RESTORE
        // =====================================================================
        // Returns the name of the current database.
        private static string DbName()
        {
            using (SqlConnection c = DatabaseHelper.GetConnection())
                return c.Database;
        }

        // Makes a safe SQL identifier: [name] (escapes the closing bracket).
        private static string Quote(string name)
        {
            return "[" + name.Replace("]", "]]") + "]";
        }

        // Shows the latest BACKUP entry from dbo.AuditLog in lblLastBackup.
        // Called by: ShowView, BackupNow.
        private void ShowLastBackup()
        {
            DataTable dt = DatabaseHelper.GetTable(
                "SELECT TOP 1 ActionDate, ISNULL(ActionBy, N'(not recorded)') AS ActionBy FROM dbo.AuditLog " +
                "WHERE TableName = N'Database' AND ActionType = N'BACKUP' ORDER BY AuditID DESC");
            lblLastBackup.Text = dt.Rows.Count == 0
                ? "No backup has been made from this system yet."
                : "Last backup: " + Convert.ToDateTime(dt.Rows[0]["ActionDate"]).ToString("MMM dd, yyyy hh:mm tt") +
                  " by " + Convert.ToString(dt.Rows[0]["ActionBy"]);
        }

        // Asks for a file path, then runs BACKUP DATABASE on the SQL Server. Logs the backup in dbo.AuditLog.
        // Called by: btnBackup.Click.
        private void BackupNow()
        {
            RequireAdminOnly();
            string db = DbName();
            string path;

            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "Save database backup";
                dlg.Filter = "SQL Server backup (*.bak)|*.bak";
                dlg.FileName = db + "_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".bak";

                // SQL Server writes the file, so its own backup folder is the safest place to start
                object def = DatabaseHelper.ExecuteScalar("SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(500))");
                string defDir = def == null || def == DBNull.Value ? "" : Convert.ToString(def);
                if (defDir.Length > 0 && Directory.Exists(defDir)) dlg.InitialDirectory = defDir;

                if (dlg.ShowDialog() != DialogResult.OK) return;
                path = dlg.FileName;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                using (SqlConnection con = DatabaseHelper.GetConnection())
                using (SqlCommand cmd = new SqlCommand("BACKUP DATABASE " + Quote(db) + " TO DISK = @p WITH INIT, CHECKSUM", con))
                {
                    cmd.CommandTimeout = 0;
                    cmd.Parameters.AddWithValue("@p", path);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            // SQL errors 3201 / 3013 / 3041 = SQL Server cannot write to that location (path or permission problem).
            catch (SqlException ex)
            {
                if (ex.Number == 3201 || ex.Number == 3013 || ex.Number == 3041)
                    throw new InvalidUserInputException(
                        "SQL Server could not write the backup to this location." + Environment.NewLine +
                        "Choose another folder, for example the default backup folder of SQL Server.");
                throw;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            // Audit log (Details column is limited, so cut at 240 characters).
            string details = "Backup: " + path;
            if (details.Length > 240) details = details.Substring(0, 240);
            DatabaseHelper.ExecuteNonQuery(
                "INSERT INTO dbo.AuditLog (TableName, RecordID, ActionType, Details) VALUES (N'Database', N'DB', N'BACKUP', @d)",
                new Dictionary<string, object> { { "@d", details } });

            ShowLastBackup();
            UiMessage.Info("Backup saved:" + Environment.NewLine + path +
                           Environment.NewLine + Environment.NewLine +
                           "The file is on the computer where SQL Server runs. Copy it to a safe place.");
        }

        // Restores the database from a .bak file, then closes the application.
        // Steps: choose file -> read header (must be THIS database) -> confirm -> RESTORE on master connection.
        // Called by: btnRestore.Click.
        private void RestoreNow()
        {
            RequireAdminOnly();
            string db = DbName();
            string path;

            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Choose the backup file";
                dlg.Filter = "SQL Server backup (*.bak)|*.bak";
                if (dlg.ShowDialog() != DialogResult.OK) return;
                path = dlg.FileName;
            }

            // connect to "master" (a database cannot restore itself while it is in use)
            SqlConnectionStringBuilder b;
            using (SqlConnection tmp = DatabaseHelper.GetConnection())
                b = new SqlConnectionStringBuilder(tmp.ConnectionString);
            b.InitialCatalog = "master";

            DateTime? backupDate = null;
            try
            {
                Cursor = Cursors.WaitCursor;

                // 1. read the backup header: is it really a backup of THIS database?
                DataTable header = new DataTable();
                using (SqlConnection con = new SqlConnection(b.ConnectionString))
                using (SqlCommand cmd = new SqlCommand("RESTORE HEADERONLY FROM DISK = @p", con))
                {
                    cmd.Parameters.AddWithValue("@p", path);
                    using (SqlDataAdapter da = new SqlDataAdapter(cmd)) da.Fill(header);
                }
                if (header.Rows.Count == 0 ||
                    !string.Equals(Convert.ToString(header.Rows[0]["DatabaseName"]), db, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidUserInputException("This file is not a backup of the " + db + " database.");
                if (header.Columns.Contains("BackupFinishDate") && header.Rows[0]["BackupFinishDate"] != DBNull.Value)
                    backupDate = Convert.ToDateTime(header.Rows[0]["BackupFinishDate"]);
            }
            catch (SqlException ex)
            {
                // SQL errors 3201 / 3013 / 3241 / 3203 = SQL Server cannot read or open the backup file.
                if (ex.Number == 3201 || ex.Number == 3013 || ex.Number == 3241 || ex.Number == 3203)
                    throw new InvalidUserInputException(
                        "SQL Server cannot read this file. Put the .bak file in a folder that SQL Server can open " +
                        "(for example its backup folder) and try again.");
                throw;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            DialogResult answer = MessageBox.Show(
                "Restore the database from this backup?" + Environment.NewLine + Environment.NewLine +
                "File: " + Path.GetFileName(path) + Environment.NewLine +
                "Backup date: " + (backupDate.HasValue ? backupDate.Value.ToString("MMM dd, yyyy hh:mm tt") : "unknown") +
                Environment.NewLine + Environment.NewLine +
                "All data entered AFTER this backup will be LOST. This cannot be undone.",
                "Restore database", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;

            // 2. restore: SINGLE_USER kicks out other connections; on failure we go back to MULTI_USER.
            try
            {
                Cursor = Cursors.WaitCursor;
                SqlConnection.ClearAllPools();

                string q = Quote(db);
                string sql =
                    "ALTER DATABASE " + q + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                    "BEGIN TRY " +
                    "  RESTORE DATABASE " + q + " FROM DISK = @p WITH REPLACE; " +
                    "END TRY " +
                    "BEGIN CATCH " +
                    "  ALTER DATABASE " + q + " SET MULTI_USER; " +
                    "  THROW; " +
                    "END CATCH; " +
                    "ALTER DATABASE " + q + " SET MULTI_USER;";

                using (SqlConnection con = new SqlConnection(b.ConnectionString))
                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandTimeout = 0;
                    cmd.Parameters.AddWithValue("@p", path);
                    con.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            finally
            {
                Cursor = Cursors.Default;
                SqlConnection.ClearAllPools();
            }

            MessageBox.Show("The database was restored." + Environment.NewLine +
                            "The application will close now. Please open it again.",
                            "Restore complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Application.Exit();
        }
    }

    // =========================================================================
    //  Change password window (Admin only: click your name at the bottom of the sidebar)
    // =========================================================================
    /// <summary>Small dialog to change the signed-in user's own password (calls sp_User_ChangePassword).</summary>
    public class frmChangePassword : Form
    {
        // ---- Controls ----
        private TextBox txtOld, txtNew, txtConfirm;
        private Button btnSave, btnCancel;
        private readonly FormCheck _check = new FormCheck();

        // Builds the whole dialog in code. Called by: the sidebar (name label at the bottom).
        public frmChangePassword()
        {
            Text = "Change password";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(440, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Padding = new Padding(16);

            txtOld = Ui.Box("txtOld", 100);
            txtOld.UseSystemPasswordChar = true;
            txtNew = Ui.Box("txtNew", 100);
            txtNew.UseSystemPasswordChar = true;
            txtConfirm = Ui.Box("txtConfirm", 100);
            txtConfirm.UseSystemPasswordChar = true;

            btnSave = Ui.Btn("btnSavePwd", "Save password", 170, 38);
            btnCancel = Ui.Btn("btnCancelPwd", "Cancel", 110, 38);

            Label title = new Label
            {
                Text = "Change password",
                AutoSize = true,
                Font = Theme.Heading(14f),
                ForeColor = Theme.Navy,
                Tag = "caption",
                Margin = new Padding(0, 0, 0, 4)
            };
            Label sub = new Label
            {
                Text = "Use at least 8 characters with letters and numbers.",
                AutoSize = true,
                ForeColor = Theme.Muted,
                Tag = "caption",
                Margin = new Padding(0, 0, 0, 12)
            };

            FlowLayoutPanel flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(22, 18, 22, 0)
            };
            flow.Controls.Add(title);
            flow.Controls.Add(sub);
            flow.Controls.Add(Ui.Field("Current password", txtOld, 376));
            flow.Controls.Add(Ui.Field("New password", txtNew, 376));
            flow.Controls.Add(Ui.Field("Confirm new password", txtConfirm, 376));

            // the two buttons are centered under the fields
            Panel buttonBar = new Panel { Size = new Size(376, 50), Margin = new Padding(0, 14, 0, 0) };
            int gap = 12;
            int startX = (buttonBar.Width - (btnSave.Width + gap + btnCancel.Width)) / 2;
            btnSave.Location = new Point(startX, 4);
            btnCancel.Location = new Point(startX + btnSave.Width + gap, 4);
            buttonBar.Controls.Add(btnSave);
            buttonBar.Controls.Add(btnCancel);
            flow.Controls.Add(buttonBar);

            CardPanel card = new CardPanel { Dock = DockStyle.Fill, Radius = 12 };
            card.Controls.Add(flow);
            Controls.Add(card);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
            btnCancel.DialogResult = DialogResult.Cancel;
            btnSave.Click += (s, e) => SavePassword();

            Theme.Apply(this);
        }

        // Validates the three boxes, then calls sp_User_ChangePassword with hashed old/new passwords.
        // Called by: btnSave.Click.
        private void SavePassword()
        {
            try
            {
                if (!Session.IsAdmin)
                    throw new InvalidUserInputException("Only an Admin can change passwords. Please ask the Admin.");

                _check.Reset();
                _check.Fail(txtOld, txtOld.Text.Length == 0, "Enter your current password.");

                string err = PasswordRules.Check(txtNew.Text);
                _check.Fail(txtNew, err != null, err ?? "");
                _check.Fail(txtNew, err == null && txtNew.Text == txtOld.Text, "The new password must be different from the current one.");
                _check.Fail(txtConfirm, txtConfirm.Text != txtNew.Text, "The passwords do not match.");
                _check.Throw();

                // Check the current password here (the salt is inside the stored hash). Only a correct
                // password sends the stored hash to the procedure; a wrong one sends "x" and SQL answers 50064.
                DataTable current = DatabaseHelper.GetTable("sp_User_GetHash",
                    new Dictionary<string, object> { { "@Username", Session.Username } },
                    CommandType.StoredProcedure);
                string stored = current.Rows.Count == 0 ? null : Convert.ToString(current.Rows[0]["PasswordHash"]);
                bool oldOk = SecurityHelper.VerifyPassword(txtOld.Text, stored);

                DatabaseHelper.ExecuteNonQuery("dbo.sp_User_ChangePassword", new Dictionary<string, object>
                {
                    { "@Username", Session.Username },
                    { "@OldHash", oldOk ? stored : "x" },
                    { "@NewHash", SecurityHelper.HashPassword(txtNew.Text) }
                }, CommandType.StoredProcedure);

                UiMessage.Info("Your password was changed.");
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
        }
    }
}