using System.Data;
using Microsoft.Data.SqlClient;

namespace GarmentPOS.Core.Data;

/// <summary>Thin ADO.NET helper around the local SQL Server (LocalDB) database. All queries are parameterised.</summary>
public static class Db
{
    public static string ConnectionString { get; set; } =
        @"Server=(localdb)\MSSQLLocalDB;Database=GarmentPOS;Integrated Security=True;TrustServerCertificate=True";

    public static SqlConnection Open()
    {
        var c = new SqlConnection(ConnectionString);
        c.Open();
        return c;
    }

    public static SqlCommand Command(SqlConnection conn, SqlTransaction? tx, string sql, params (string Name, object? Value)[] p)
    {
        var cmd = new SqlCommand(sql, conn, tx);
        foreach (var (name, value) in p)
            cmd.Parameters.AddWithValue(name.StartsWith('@') ? name : "@" + name, value ?? DBNull.Value);
        return cmd;
    }

    // ---------- standalone (own connection) ----------
    public static List<T> Query<T>(string sql, Func<SqlDataReader, T> map, params (string, object?)[] p)
    {
        using var c = Open();
        return Query(c, null, sql, map, p);
    }

    public static int Execute(string sql, params (string, object?)[] p)
    {
        using var c = Open();
        return Execute(c, null, sql, p);
    }

    public static T Scalar<T>(string sql, params (string, object?)[] p)
    {
        using var c = Open();
        return Scalar<T>(c, null, sql, p);
    }

    public static DataTable Table(string sql, params (string, object?)[] p)
    {
        using var c = Open();
        using var cmd = Command(c, null, sql, p);
        using var da = new SqlDataAdapter(cmd);
        var dt = new DataTable();
        da.Fill(dt);
        return dt;
    }

    // ---------- inside a connection / transaction ----------
    public static List<T> Query<T>(SqlConnection c, SqlTransaction? tx, string sql, Func<SqlDataReader, T> map, params (string, object?)[] p)
    {
        using var cmd = Command(c, tx, sql, p);
        using var r = cmd.ExecuteReader();
        var list = new List<T>();
        while (r.Read()) list.Add(map(r));
        return list;
    }

    public static int Execute(SqlConnection c, SqlTransaction? tx, string sql, params (string, object?)[] p)
    {
        using var cmd = Command(c, tx, sql, p);
        return cmd.ExecuteNonQuery();
    }

    public static T Scalar<T>(SqlConnection c, SqlTransaction? tx, string sql, params (string, object?)[] p)
    {
        using var cmd = Command(c, tx, sql, p);
        var v = cmd.ExecuteScalar();
        if (v is null || v is DBNull) return default!;
        var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(v, target);
    }

    /// <summary>Runs work inside a single ACID transaction; rolls back on any exception.</summary>
    public static T InTransaction<T>(Func<SqlConnection, SqlTransaction, T> work)
    {
        using var c = Open();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            var result = work(c, tx);
            tx.Commit();
            return result;
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }

    public static void InTransaction(Action<SqlConnection, SqlTransaction> work) =>
        InTransaction<object?>((c, tx) => { work(c, tx); return null; });

    // ---------- reader helpers ----------
    public static string Str(this SqlDataReader r, string col) => r[col] is DBNull ? "" : Convert.ToString(r[col])!;
    public static int Int(this SqlDataReader r, string col) => r[col] is DBNull ? 0 : Convert.ToInt32(r[col]);
    public static int? IntN(this SqlDataReader r, string col) => r[col] is DBNull ? null : Convert.ToInt32(r[col]);
    public static decimal Dec(this SqlDataReader r, string col) => r[col] is DBNull ? 0m : Convert.ToDecimal(r[col]);
    public static bool Bool(this SqlDataReader r, string col) => r[col] is not DBNull && Convert.ToBoolean(r[col]);
    public static DateTime Date(this SqlDataReader r, string col) => r[col] is DBNull ? DateTime.MinValue : Convert.ToDateTime(r[col]);
}
