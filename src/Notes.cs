using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.IO;

public sealed class Notes : IDisposable
{
    const string Lib = "winsqlite3.dll";
    [DllImport(Lib, CharSet = CharSet.Unicode)] static extern int sqlite3_open16(string path, out IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib, CharSet = CharSet.Unicode)] static extern int sqlite3_prepare16_v2(IntPtr db, string sql, int size, out IntPtr stmt, IntPtr tail);
    [DllImport(Lib)] static extern int sqlite3_bind_blob(IntPtr stmt, int index, byte[] data, int length, IntPtr lifetime);
    [DllImport(Lib)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib)] static extern long sqlite3_column_int64(IntPtr stmt, int column);
    [DllImport(Lib)] static extern int sqlite3_column_bytes(IntPtr stmt, int column);
    [DllImport(Lib)] static extern IntPtr sqlite3_column_blob(IntPtr stmt, int column);
    IntPtr db;
    public Notes(string directory)
    {
        Directory.CreateDirectory(directory);
        try
        {
            Check(sqlite3_open16(Path.Combine(directory, "notes.db"), out db));
            Query("CREATE TABLE IF NOT EXISTS notes(id INTEGER PRIMARY KEY, body BLOB NOT NULL)");
        }
        catch { Dispose(); throw; }
    }
    static void Check(int code) { if (code != 0) throw new IOException(); }
    public record Entry(long Id, string Body) { public override string ToString() => Body; }
    public List<Entry> Read() => Query("SELECT id,body FROM notes ORDER BY id DESC");
    public void Save(long id, string body) => Query(id == 0 ? "INSERT INTO notes(body) VALUES (?)" : $"UPDATE notes SET body=? WHERE id={id}", Vault.Seal(body));
    public void Delete(long id) => Query(id == 0 ? "DELETE FROM notes" : $"DELETE FROM notes WHERE id={id}");
    List<Entry> Query(string sql, byte[]? data = null)
    {
        ObjectDisposedException.ThrowIf(db == 0, this);
        Check(sqlite3_prepare16_v2(db, sql, -1, out var stmt, 0));
        try
        {
            if (data != null) Check(sqlite3_bind_blob(stmt, 1, data, data.Length, -1));
            var entries = new List<Entry>();
            int rc;
            while ((rc = sqlite3_step(stmt)) == 100)
            {
                var bytes = new byte[sqlite3_column_bytes(stmt, 1)];
                Marshal.Copy(sqlite3_column_blob(stmt, 1), bytes, 0, bytes.Length);
                entries.Add(new(sqlite3_column_int64(stmt, 0), Vault.Open(bytes)));
            }
            if (rc != 101) throw new IOException();
            return entries;
        }
        finally { sqlite3_finalize(stmt); }
    }
    public void Dispose() { if (db != 0) { sqlite3_close(db); db = 0; } }
}
