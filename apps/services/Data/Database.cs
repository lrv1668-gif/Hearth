using System.Data.Common;
using Microsoft.Data.Sqlite;
using Data.Abstractions;

namespace Data
{
    public sealed class Database : IDatabase
    {
        private readonly string _cs;

        public Database(string dbPath)
        {
            _cs = $"Data Source={dbPath}";

            // WAL lets readers run alongside a writer (e.g. a cache write while an endpoint
            // reads). The mode is stored in the file, so setting it once per start is enough.
            NonQuery("PRAGMA journal_mode=WAL");
        }

        private SqliteConnection Open()
        {
            var conn = new SqliteConnection(_cs);
            conn.Open();

            return conn;
        }

        public void NonQuery(string sql, Action<DbCommand>? bind = null)
        {
            using var conn = Open();
            Run(conn, null, sql, bind);
        }

        public void NonQueryBatch(string sql, IEnumerable<Action<DbCommand>> binds)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            RunBatch(conn, tx, sql, binds);

            // Disposing without a commit (an exception above) rolls everything back
            tx.Commit();
        }

        public IEnumerable<T> Query<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null)
        {
            using var conn = Open();
            return Read(conn, null, sql, map, bind);
        }

        public T? QueryOne<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null)
        {
            using var conn = Open();
            return ReadOne(conn, null, sql, map, bind);
        }

        public void InTransaction(Action<IDatabase> work)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            work(new TransactionDatabase(conn, tx));

            // Disposing without a commit (work threw) rolls everything back
            tx.Commit();
        }

        private static SqliteCommand Command(SqliteConnection conn, SqliteTransaction? tx, string sql, Action<DbCommand>? bind)
        {
            var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            bind?.Invoke(cmd);

            return cmd;
        }

        private static void Run(SqliteConnection conn, SqliteTransaction? tx, string sql, Action<DbCommand>? bind)
        {
            using var cmd = Command(conn, tx, sql, bind);
            cmd.ExecuteNonQuery();
        }

        private static void RunBatch(SqliteConnection conn, SqliteTransaction tx, string sql, IEnumerable<Action<DbCommand>> binds)
        {
            using var cmd = Command(conn, tx, sql, null);

            foreach (var bind in binds)
            {
                cmd.Parameters.Clear();
                bind(cmd);
                cmd.ExecuteNonQuery();
            }
        }

        private static List<T> Read<T>(SqliteConnection conn, SqliteTransaction? tx, string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind)
        {
            using var cmd = Command(conn, tx, sql, bind);
            using var r = cmd.ExecuteReader();

            var results = new List<T>();
            while (r.Read()) results.Add(map(r));

            return results;
        }

        private static T? ReadOne<T>(SqliteConnection conn, SqliteTransaction? tx, string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind)
        {
            using var cmd = Command(conn, tx, sql, bind);
            using var r = cmd.ExecuteReader();

            return r.Read() ? map(r) : default;
        }

        /// <summary>
        /// The <see cref="IDatabase"/> handed to <see cref="InTransaction"/>'s work: every call
        /// runs on its one connection inside its one transaction. A batch or a nested
        /// transaction joins it rather than starting another.
        /// </summary>
        private sealed class TransactionDatabase(SqliteConnection conn, SqliteTransaction tx) : IDatabase
        {
            public void NonQuery(string sql, Action<DbCommand>? bind = null) => Run(conn, tx, sql, bind);

            public void NonQueryBatch(string sql, IEnumerable<Action<DbCommand>> binds) => RunBatch(conn, tx, sql, binds);

            public IEnumerable<T> Query<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null) =>
                Read(conn, tx, sql, map, bind);

            public T? QueryOne<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null) =>
                ReadOne(conn, tx, sql, map, bind);

            public void InTransaction(Action<IDatabase> work) => work(this);
        }
    }
}
