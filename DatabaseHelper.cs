using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace OtegoEMS
{
    #region 1. TRANSACTION COMMAND MODEL (DbCommandInfo)

    /// <summary>Isang SQL command na naka-queue para sa ExecuteTransaction.</summary>
    public class DbCommandInfo
    {
        public string Sql { get; set; }
        public Dictionary<string, object> Parameters { get; set; }
        public CommandType Type { get; set; } = CommandType.Text;
    }

    #endregion

    /// <summary>
    /// Centralized database helper ng buong OtegoEMS.
    /// Lahat ng query ay PARAMETERIZED kaya protektado laban sa SQL injection.
    /// </summary>
    public static class DatabaseHelper
    {
        #region 2. CONNECTION FACTORY & SESSION CONTEXT AUDIT HOOK

        // Kinukuha ang "OtegoDB" connection string mula sa App.config
        private static readonly string _connectionString =
            ConfigurationManager.ConnectionStrings["OtegoDB"].ConnectionString;

        public static SqlConnection GetConnection()
        {
            SqlConnection con = new SqlConnection(_connectionString);

            // AUDIT HOOK: Tuwing magbubukas ang connection, ipinapasa ang Session.Username sa SQL Server
            // via sp_set_session_context para mabasa ng SQL triggers at mailagay sa AuditLog.ActionBy.
            con.StateChange += (sender, e) =>
            {
                if (e.CurrentState != ConnectionState.Open || !Session.IsLoggedIn) return;

                try
                {
                    using (SqlCommand cmd = new SqlCommand("sp_set_session_context", (SqlConnection)sender))
                    {
                        cmd.CommandType = CommandType.StoredProcedure;
                        cmd.Parameters.AddWithValue("@key", "Username");
                        cmd.Parameters.AddWithValue("@value", Session.Username);
                        cmd.ExecuteNonQuery();
                    }
                }
                catch (SqlException)
                {
                    // Fallback para sa older SQL Server versions (bago ang 2016) na walang sp_set_session_context
                }
            };

            return con;
        }

        // Nilalagay ang parameters sa SqlCommand. null -> DBNull.Value; byte[] / @Photo -> VarBinary(MAX).
        private static void AddParameters(SqlCommand cmd, Dictionary<string, object> parameters)
        {
            if (parameters == null) return;

            foreach (KeyValuePair<string, object> kv in parameters)
            {
                if (kv.Value is byte[] || kv.Key.Equals("@Photo", StringComparison.OrdinalIgnoreCase))
                {
                    // Explicit SqlDbType.VarBinary(-1) ang kailangan dahil nag-e-error ang AddWithValue kapag null ang byte[]
                    SqlParameter photo = cmd.Parameters.Add(kv.Key, SqlDbType.VarBinary, -1);
                    photo.Value = kv.Value ?? DBNull.Value;
                }
                else
                {
                    cmd.Parameters.AddWithValue(kv.Key, kv.Value ?? DBNull.Value);
                }
            }
        }

        #endregion

        #region 3. QUERY EXECUTION HELPERS (GetTable, ExecuteNonQuery, ExecuteScalar, GetComboItems)

        /// <summary>SELECT queries o stored procedures na nagbabalik ng rows -> DataTable.</summary>
        public static DataTable GetTable(string sql, Dictionary<string, object> parameters = null,
                                         CommandType type = CommandType.Text)
        {
            DataTable dt = new DataTable();
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.CommandType = type;
                AddParameters(cmd, parameters);
                using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                {
                    da.Fill(dt); // Automatic binubuksan at isinasara ng SqlDataAdapter ang connection
                }
            }
            return dt;
        }

        /// <summary>INSERT / UPDATE / DELETE / Stored Procedure na walang result set. Returns affected row count.</summary>
        public static int ExecuteNonQuery(string sql, Dictionary<string, object> parameters = null,
                                          CommandType type = CommandType.Text)
        {
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.CommandType = type;
                AddParameters(cmd, parameters);
                con.Open();
                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>Nagbabalik ng isang single value (gaya ng COUNT(*), NextID, o Photo bytes).</summary>
        public static object ExecuteScalar(string sql, Dictionary<string, object> parameters = null,
                                           CommandType type = CommandType.Text)
        {
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.CommandType = type;
                AddParameters(cmd, parameters);
                con.Open();
                return cmd.ExecuteScalar();
            }
        }

        /// <summary>
        /// Naglo-load ng ComboBox items mula sa 2-column SELECT query:
        /// Column 0 = Value (e.g. DeptCode), Column 1 = Name (naka-format bilang "CODE - Name").
        /// </summary>
        public static List<ComboItem> GetComboItems(string sql)
        {
            List<ComboItem> items = new List<ComboItem>();
            using (SqlConnection con = GetConnection())
            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                con.Open();
                using (SqlDataReader reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        items.Add(new ComboItem
                        {
                            Value = reader.GetString(0),
                            Text = reader.GetString(0) + " - " + reader.GetString(1)
                        });
                    }
                }
            }
            return items;
        }

        #endregion

        #region 4. TRANSACTIONS, CONNECTION TEST & SQL ERROR TRANSLATOR

        /// <summary>
        /// Pinapatakbo ang maraming SQL commands sa loob ng iisang C# SqlTransaction.
        /// Kapag may pumalya kahit isa, automatic ROLLBACK lahat.
        /// </summary>
        public static void ExecuteTransaction(Queue<DbCommandInfo> commands)
        {
            using (SqlConnection con = GetConnection())
            {
                con.Open();
                SqlTransaction tran = con.BeginTransaction();
                try
                {
                    while (commands.Count > 0)
                    {
                        DbCommandInfo info = commands.Dequeue();
                        using (SqlCommand cmd = new SqlCommand(info.Sql, con, tran))
                        {
                            cmd.CommandType = info.Type;
                            AddParameters(cmd, info.Parameters);
                            cmd.ExecuteNonQuery();
                        }
                    }
                    tran.Commit();
                }
                catch
                {
                    tran.Rollback();
                    throw;
                }
            }
        }

        /// <summary>Tine-test kung buhay ang SQL Server connection (tinatawag pag-load ng frmMain).</summary>
        public static bool TestConnection(out string error)
        {
            try
            {
                using (SqlConnection con = GetConnection())
                {
                    con.Open();
                }
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Isinasalin ang raw SQL Server error numbers (50000+ custom THROW, 2627 duplicate, 547 FK, etc.)
        /// sa malinaw na user-friendly message.
        /// </summary>
        public static string GetFriendlyError(SqlException ex)
        {
            // Custom business rule errors mula sa stored procedures
            switch (ex.Number)
            {
                case 50004: return "Employee not found. It may have already been deleted.";
                case 50013: return "Cannot delete: this department still has active employees.";
                case 50023: return "Cannot delete: active employees are still assigned to this position.";
            }

            // Iba pang custom THROW errors (50000 pataas) ay diretsong ipinapakita ang message mula sa SQL
            if (ex.Number >= 50000)
                return ex.Message;

            // Standard SQL Server engine errors
            switch (ex.Number)
            {
                case 2627:
                case 2601:
                    return "Duplicate record: this ID/Code already exists.";
                case 547:
                    return "Cannot continue: this record is linked to other records or breaks a table rule.";
                case -1:
                case 2:
                case 53:
                case 18456:
                    return "Cannot connect to SQL Server. Check the connection string in App.config and make sure SQL Server is running.";
                default:
                    return "Database error (#" + ex.Number + "): " + ex.Message;
            }
        }

        #endregion
    }
}