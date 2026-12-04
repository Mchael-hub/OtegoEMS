using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace OtegoEMS
{
    #region 1. FORM VALIDATION HELPER (FormCheck)

    /// <summary>
    /// Helper class na ginagamit sa iba't ibang forms (gaya ng frmAttendance, frmAdmin, frmChangePassword)
    /// para i-highlight nang pula ang mga invalid inputs at i-focus ang pinakaunang error.
    /// </summary>
    public class FormCheck
    {
        private readonly ErrorMarker _marker = new ErrorMarker();
        private readonly List<string> _errors = new List<string>();
        private Control _first; // Nagtatanda kung aling control ang unang nag-fail para doon mag-Focus()

        /// <summary>Nililinis ang lahat ng red highlights at stored error messages bago mag-validate ulit.</summary>
        public void Reset()
        {
            _marker.Clear();
            _errors.Clear();
            _first = null;
        }

        /// <summary>
        /// Ginagawang pula ang border ng control kapag true ang "bad" condition
        /// at idinaragdag ang error message sa listahan.
        /// </summary>
        public void Fail(Control c, bool bad, string message)
        {
            if (!bad) return;
            _marker.SetError(c, message);
            _errors.Add(message);
            if (_first == null) _first = c;
        }

        /// <summary>
        /// Kapag may naitalang error, magfo-focus sa unang invalid field at magbabato ng InvalidUserInputException.
        /// </summary>
        public void Throw()
        {
            if (_errors.Count == 0) return;

            if (_first != null) _first.Focus();

            // Kapag 1 lang ang error, yung eksaktong message ang ipapakita; kapag marami, general prompt
            string msg = _errors.Count == 1
                ? _errors[0]
                : "Please complete the required fields highlighted in red.";

            throw new InvalidUserInputException(msg);
        }
    }

    #endregion

    #region 2. PASSWORD POLICY VALIDATOR (PasswordRules)

    /// <summary>Centralized password strength rules para sa Add User, Reset Password, at Change Password.</summary>
    public static class PasswordRules
    {
        /// <summary>
        /// Nagbabalik ng error message kapag mahina/invalid ang password, o null kapag pasado sa lahat ng rules.
        /// </summary>
        public static string Check(string password)
        {
            if (string.IsNullOrEmpty(password))
                return "Password is required.";
            if (password.Length < 8)
                return "Password must be at least 8 characters.";

            // Dapat may kahit 1 letter AT kahit 1 number
            bool letter = false, digit = false;
            foreach (char c in password)
            {
                if (char.IsLetter(c)) letter = true;
                if (char.IsDigit(c)) digit = true;
            }

            if (!letter || !digit)
                return "Password must contain letters and numbers.";

            return null; // Pasado
        }
    }

    #endregion
}