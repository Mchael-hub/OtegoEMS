using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace OtegoEMS
{
    // ===== FILE: 15_frmLogin.cs =====
    // Sign-in screen shown first. Admin and Staff both use it; the role comes from the database.
    // DB: sp_User_GetHash + sp_User_Login (the password is verified here with PBKDF2). Failed attempts are counted here (max 5).
    // Also holds LogoBadge, the small painted logo on the left panel.

    // Create a BLANK Form named frmLogin, then paste this whole file over it.
    // The whole design is built in code, so there is nothing to drag.
    // Do NOT double-click the form (everything is already hooked up in the constructor).
    /// <summary>Login form: builds the sign-in UI in code and calls sp_User_Login.</summary>
    public partial class frmLogin : Form
    {
        // ---- Controls ----
        private TextBox txtUsername;
        private TextBox txtPassword;
        private CheckBox chkShow;
        private Button btnLogin;
        private Label lblError;
        private int _attempts = 0;

        // ---- Layout panels and helpers ----
        private Panel _left, _brandBox, _right, _card;
        private CardPanel _outer;
        private ErrorMarker _err = new ErrorMarker();
        private InputBox _boxUser, _boxPass;

        // =====================================================================
        //  CONSTRUCTOR
        // =====================================================================
        // Sets up the form. Calls: InitializeComponent, BuildUi.
        public frmLogin()
        {
            InitializeComponent();
            BuildUi();                 // built here (not in Load) so it scales with Windows display scaling
        }

        // =====================================================================
        //  BUILD UI
        // =====================================================================
        // Builds the whole login design in code: left brand panel and right sign-in card.
        // Called by: constructor.
        private void BuildUi()
        {
            Text = "Otego EMS - Sign in";
            Font = Theme.Body(10f);
            ClientSize = new Size(960, 600);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Surface;

            // ================= LEFT: brand panel =================
            _left = new DecoPanel { Dock = DockStyle.Left, Width = 380, BackColor = Theme.Navy };   // navy + soft circles

            // Transparent, so no box shows over the soft circles
            _brandBox = new Panel { Size = new Size(300, 190), BackColor = Color.Transparent };
            LogoBadge badge = new LogoBadge { Location = new Point(0, 0), Size = new Size(60, 60) };
            Label brand = new Label
            {
                Text = "OTEGO CO.",
                ForeColor = Color.White,
                Font = Theme.Heading(26f),
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(-5, 80)
            };
            Panel accent = new Panel { BackColor = Theme.Primary, Size = new Size(56, 4), Location = new Point(2, 134) };
            Label tag = new Label
            {
                Text = "Employee Management System",
                ForeColor = Theme.NavyText,
                Font = Theme.Body(11f),
                AutoSize = true,
                BackColor = Color.Transparent,
                Location = new Point(0, 150)
            };
            // Everything in the brand box is centered horizontally (box width = 300)
            badge.Location = new Point((300 - badge.Width) / 2, 0);
            brand.Location = new Point((300 - brand.PreferredWidth) / 2, 80);
            accent.Location = new Point((300 - accent.Width) / 2, 134);
            tag.Location = new Point((300 - tag.PreferredWidth) / 2, 150);
            _brandBox.Controls.Add(badge);
            _brandBox.Controls.Add(brand);
            _brandBox.Controls.Add(accent);
            _brandBox.Controls.Add(tag);

            Label foot = new Label
            {
                Text = "Secure staff access   ·   © 2026 Otego Company",
                ForeColor = Theme.NavyText,
                Font = Theme.Body(9f),
                Dock = DockStyle.Bottom,
                Height = 44,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent
            };
            _left.Controls.Add(_brandBox);
            _left.Controls.Add(foot);
            _left.Resize += (s, e) => CenterIn(_left, _brandBox);

            // ================= RIGHT: sign-in card =================
            _right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };    // gray page
            _outer = new CardPanel { Size = new Size(468, 510), Radius = 16 };            // rounded, bordered card
            _card = new Panel { Location = new Point(44, 42), Size = new Size(380, 430), BackColor = Theme.Surface };
            _outer.Controls.Add(_card);

            Label title = new Label
            {
                Text = "Welcome back",
                ForeColor = Theme.Navy,
                Font = Theme.Heading(24f),
                AutoSize = true,
                Location = new Point(-5, 0)
            };
            Label sub = new Label
            {
                Text = "Sign in to your account to continue.",
                ForeColor = Theme.Muted,
                Font = Theme.Body(10.5f),
                AutoSize = true,
                Location = new Point(0, 50)
            };

            Label lblU = new Label
            {
                Text = "Username",
                ForeColor = Theme.Muted,
                Font = Theme.Body(9.5f),
                AutoSize = true,
                Location = new Point(0, 100)
            };
            txtUsername = Ui.Box("txtUsername", 50);
            txtUsername.Font = Theme.Body(11f);
            InputBox boxU = new InputBox(txtUsername);
            _boxUser = boxU;
            boxU.SetBounds(0, 124, 380, 40);

            Label lblP = new Label
            {
                Text = "Password",
                ForeColor = Theme.Muted,
                Font = Theme.Body(9.5f),
                AutoSize = true,
                Location = new Point(0, 180)
            };
            txtPassword = Ui.Box("txtPassword", 100);
            txtPassword.Font = Theme.Body(11f);
            txtPassword.UseSystemPasswordChar = true;
            InputBox boxP = new InputBox(txtPassword);
            _boxPass = boxP;
            boxP.SetBounds(0, 204, 380, 40);

            chkShow = new CheckBox
            {
                Text = "Show password",
                ForeColor = Theme.Muted,
                Font = Theme.Body(9.5f),
                AutoSize = true,
                Location = new Point(0, 256)
            };
            chkShow.CheckedChanged += (s, ev) => txtPassword.UseSystemPasswordChar = !chkShow.Checked;

            lblError = new Label
            {
                ForeColor = Theme.Danger,
                Font = Theme.Body(9.5f),
                AutoSize = false,
                Size = new Size(380, 24),
                Location = new Point(0, 288),
                Text = ""
            };

            btnLogin = new ModernButton
            {
                Name = "btnLogin",
                Text = "Sign in",
                Kind = ButtonKind.Primary,
                Font = Theme.Heading(11f),
                Size = new Size(380, 46),
                Location = new Point(0, 322)
            };
            btnLogin.Click += (s, ev) => DoLogin();

            // Small help text under the button (Staff passwords are reset by the Admin)
            Label lblHint = new Label
            {
                Text = "Forgot your password? Ask the Administrator to reset it.",
                ForeColor = Theme.Muted,
                Font = Theme.Body(9f),
                AutoSize = false,
                Size = new Size(380, 24),
                Location = new Point(0, 384),
                TextAlign = ContentAlignment.MiddleCenter
            };

            _card.Controls.Add(lblHint);
            _card.Controls.Add(title);
            _card.Controls.Add(sub);
            _card.Controls.Add(lblU);
            _card.Controls.Add(boxU);
            _card.Controls.Add(lblP);
            _card.Controls.Add(boxP);
            _card.Controls.Add(chkShow);
            _card.Controls.Add(lblError);
            _card.Controls.Add(btnLogin);
            _right.Controls.Add(_outer);
            _right.Resize += (s, e) => CenterIn(_right, _outer);

            // Fill first, then Left (last added = outermost)
            Controls.Add(_right);
            Controls.Add(_left);

            AcceptButton = btnLogin;     // Enter key = Sign in
            Shown += (s, e) => { CenterIn(_left, _brandBox); CenterIn(_right, _outer); txtUsername.Focus(); };
        }

        // Puts child in the middle of parent. Called by: Resize / Shown events in BuildUi.
        private static void CenterIn(Control parent, Control child)
        {
            child.Location = new Point(Math.Max((parent.Width - child.Width) / 2, 0),
                                       Math.Max((parent.Height - child.Height) / 2, 0));
        }

        // =====================================================================
        //  LOGIN
        // =====================================================================
        // Validates the boxes, calls sp_User_Login, and starts the Session on success.
        // Called by: btnLogin.Click (also the Enter key via AcceptButton).
        // No matching row = wrong username/password; 5 failed attempts closes the form.
        private void DoLogin()
        {
            try
            {
                lblError.Text = "";
                _err.Clear();
                string user = txtUsername.Text.Trim();
                string pass = txtPassword.Text;

                // Empty fields turn red
                if (user.Length == 0) _err.SetError(txtUsername, "Username is required.");
                if (pass.Length == 0) _err.SetError(txtPassword, "Password is required.");
                if (user.Length == 0 || pass.Length == 0)
                {
                    (user.Length == 0 ? txtUsername : txtPassword).Focus();
                    throw new InvalidUserInputException("Please enter your username and password.");
                }

                btnLogin.Enabled = false;
                Cursor = Cursors.WaitCursor;

                // Step 1: get the stored (salted) hash of this user name.
                // Step 2: check the typed password here in the app.
                // Step 3: only a verified password sends the real hash to sp_User_Login; otherwise a dummy value is
                //         sent, so the result is the usual "incorrect username or password".
                string stored = GetStoredHash(user);
                bool passwordOk = SecurityHelper.VerifyPassword(pass, stored);

                DataTable dt = DatabaseHelper.GetTable("sp_User_Login",
                    new Dictionary<string, object>
                    {
                        { "@Username", user },
                        { "@PasswordHash", passwordOk ? stored : "x" }
                    },
                    CommandType.StoredProcedure);

                if (dt.Rows.Count == 0)
                {
                    _attempts++;
                    txtPassword.Clear();
                    txtPassword.Focus();

                    if (_attempts >= 5)
                    {
                        MessageBox.Show("Too many failed attempts. The application will close.",
                                        "Sign in failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        DialogResult = DialogResult.Cancel;
                        Close();
                        return;
                    }

                    _err.SetError(txtUsername, "Incorrect username or password.");
                    _err.SetError(txtPassword, "Incorrect username or password.");
                    lblError.Text = "Incorrect username or password. (" + _attempts + "/5)";
                    return;
                }

                DataRow r = dt.Rows[0];
                Session.Start(Convert.ToInt32(r["UserID"]), r["Username"].ToString(),
                              r["FullName"].ToString(), r["Role"].ToString());

                // Old SHA-256 account: save the salted hash now (the password was just verified)
                UpgradeOldHash(Convert.ToInt32(r["UserID"]), stored, pass);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (InvalidUserInputException ex)
            {
                lblError.Text = ex.Message;
            }
            // SQL errors from sp_User_Login are handled below
            catch (SqlException ex)
            {
                if (ex.Number == 50067)          // correct password, but the account is disabled
                {
                    txtPassword.Clear();
                    _err.SetError(txtUsername, ex.Message);
                    lblError.Text = ex.Message;
                }
                else
                {
                    UiMessage.ShowError(ex);
                }
            }
            catch (Exception ex)
            {
                UiMessage.ShowError(ex);
            }
            finally
            {
                Cursor = Cursors.Default;
                btnLogin.Enabled = true;
            }
        }

        // =====================================================================
        //  PASSWORD HASH HELPERS
        // =====================================================================
        // Reads the stored hash of a user name. Calls: sp_User_GetHash. Returns null if the user does not exist.
        private static string GetStoredHash(string username)
        {
            DataTable t = DatabaseHelper.GetTable("sp_User_GetHash",
                new Dictionary<string, object> { { "@Username", username } },
                CommandType.StoredProcedure);
            return t.Rows.Count == 0 ? null : Convert.ToString(t.Rows[0]["PasswordHash"]);
        }

        // Replaces an old SHA-256 hash with the new salted hash. Calls: sp_User_UpgradeHash.
        // A failure here must never block the sign in, so errors are ignored.
        private static void UpgradeOldHash(int userId, string stored, string password)
        {
            if (!SecurityHelper.NeedsUpgrade(stored)) return;
            try
            {
                DatabaseHelper.ExecuteNonQuery("dbo.sp_User_UpgradeHash", new Dictionary<string, object>
                {
                    { "@UserID", userId },
                    { "@OldHash", stored },
                    { "@NewHash", SecurityHelper.HashPassword(password) }
                }, CommandType.StoredProcedure);
            }
            catch
            {
            }
        }
    }

    // =====================================================================
    //  DECORATED LEFT PANEL
    // =====================================================================
    /// <summary>Navy panel with two big, very soft circles in the corners (pure decoration).</summary>
    internal class DecoPanel : Panel
    {
        // Double buffering so the circles do not flicker when the form is resized.
        public DecoPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
        }

        // Fills the panel, then draws a circle at the top-right and one at the bottom-left (partly outside the panel).
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            using (SolidBrush soft = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
            using (SolidBrush blue = new SolidBrush(Color.FromArgb(40, Theme.Primary)))
            {
                g.FillEllipse(soft, Width - 150, -110, 280, 280);
                g.FillEllipse(blue, -120, Height - 190, 260, 260);
            }
        }
    }

    // =====================================================================
    //  LOGO BADGE
    // =====================================================================
    /// <summary>Small rounded logo square with a white "O".</summary>
    internal class LogoBadge : Control
    {
        // Turns on custom painting and double buffering to avoid flicker.
        public LogoBadge()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        // Draws the rounded primary-color square with the letter O.
        // Called by: WinForms when the control needs painting.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            // Corners use the parent color; a transparent parent (the login brand box) means navy.
            g.Clear(Parent != null && Parent.BackColor.A == 255 ? Parent.BackColor : Theme.Navy);
            using (System.Drawing.Drawing2D.GraphicsPath p = Ui.RoundRect(new Rectangle(0, 0, Width - 1, Height - 1), 14))
            using (SolidBrush b = new SolidBrush(Theme.Primary))
            {
                g.FillPath(b, p);
            }
            using (Font f = new Font("Segoe UI Semibold", 22f))
            {
                TextRenderer.DrawText(g, "O", f, ClientRectangle, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }
}