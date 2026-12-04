using System;
using System.Security.Cryptography;
using System.Text;


namespace OtegoEMS
{
    /// <summary>Who is signed in and what role they have. Admin = full access. Staff = can manage employees (but cannot see salaries) and only view departments / positions.</summary>
    public static class Session
    {
        // ---- Current user data (set by Start, cleared by Clear) ----
        public static int UserID { get; private set; }
        public static string Username { get; private set; }
        public static string FullName { get; private set; }
        public static string Role { get; private set; }

        // ---- Role flags ----
        public static bool IsLoggedIn { get { return !string.IsNullOrEmpty(Username); } }
        public static bool IsAdmin { get { return Role == "Admin"; } }

        // // =====================================================================
        //  SESSION START / CLEAR
        // // =====================================================================
        // Saves the user after a successful login. Called by: frmLogin.
        public static void Start(int userId, string username, string fullName, string role)
        {
            UserID = userId;
            Username = username;
            FullName = fullName;
            Role = role;
        }

        // Resets the session on logout. Called by: frmMain (Logout).
        public static void Clear()
        {
            UserID = 0;
            Username = null;
            FullName = null;
            Role = null;
        }

        /// <summary>Employees: Admin and Staff may add / update / delete (Staff covers while the Admin is away).</summary>
        // // =====================================================================
        //  PERMISSION CHECKS (throw InvalidUserInputException when not allowed)
        // // =====================================================================
        public static void RequireLogin()
        {
            if (!IsLoggedIn)
                throw new InvalidUserInputException("Please sign in first.");
        }

        /// <summary>Departments and Positions: Admin only.</summary>
        public static void RequireAdmin()
        {
            if (!IsAdmin)
                throw new InvalidUserInputException("Only an Admin can add, edit or delete departments and positions.");
        }
    }

    /// <summary>
    /// Password hashing helper. New passwords use PBKDF2 (SHA-256, random salt, 100,000 rounds).
    /// Old accounts still have a plain SHA-256 hash; they keep working and are upgraded at the next sign in.
    /// Stored format: PBKDF2$SHA256$100000$[salt base64]$[hash base64]
    /// </summary>
    public static class SecurityHelper
    {
        // ---- Settings ----
        private const string Prefix = "PBKDF2$SHA256$";
        private const int Iterations = 100000;
        private const int SaltBytes = 16;
        private const int HashBytes = 32;

        // ---- Public methods ----
        /// <summary>Makes the stored text for a new password (random salt every time).</summary>
        // Called by: frmAdmin (add user, reset password, change password) and frmLogin (upgrade).
        public static string HashPassword(string password)
        {
            byte[] salt = new byte[SaltBytes];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                rng.GetBytes(salt);

            byte[] hash = Derive(password, salt, Iterations);
            return Prefix + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        /// <summary>True when the typed password matches the stored hash (new or old format).</summary>
        // Called by: frmLogin, frmChangePassword.
        public static bool VerifyPassword(string password, string stored)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(stored)) return false;

            if (stored.StartsWith(Prefix, StringComparison.Ordinal))
            {
                // new format: PBKDF2$SHA256$iterations$salt$hash
                string[] parts = stored.Split('$');
                int iterations;
                if (parts.Length != 5 || !int.TryParse(parts[2], out iterations) || iterations < 1) return false;

                byte[] salt, expected;
                try
                {
                    salt = Convert.FromBase64String(parts[3]);
                    expected = Convert.FromBase64String(parts[4]);
                }
                catch (FormatException)
                {
                    return false;
                }
                return SameBytes(Derive(password, salt, iterations), expected);
            }

            // old format: plain SHA-256 in uppercase HEX (64 characters)
            return SameBytes(Encoding.ASCII.GetBytes(LegacySha256(password)),
                             Encoding.ASCII.GetBytes(stored.Trim().ToUpperInvariant()));
        }

        /// <summary>True when the stored hash is still the old SHA-256 format (should be upgraded).</summary>
        public static bool NeedsUpgrade(string stored)
        {
            return !string.IsNullOrEmpty(stored) && !stored.StartsWith(Prefix, StringComparison.Ordinal);
        }

        // ---- Private helpers ----
        // PBKDF2 with HMAC-SHA256.
        private static byte[] Derive(string password, byte[] salt, int iterations)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
                return kdf.GetBytes(HashBytes);
        }

        // Old format: SHA-256 -> HEX (uppercase). Same as HASHBYTES('SHA2_256') + CONVERT(..., 2) in SQL.
        private static string LegacySha256(string password)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
                StringBuilder sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes)
                    sb.Append(b.ToString("X2"));
                return sb.ToString();
            }
        }

        // Compares two byte arrays in constant time (does not stop at the first difference).
        private static bool SameBytes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++)
                diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}