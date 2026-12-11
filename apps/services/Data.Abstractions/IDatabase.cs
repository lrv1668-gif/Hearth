using System.Data.Common;

namespace Data.Abstractions
{
    public interface IDatabase
    {
        void NonQuery(string sql, Action<DbCommand>? bind = null);

        /// <summary>
        /// Runs <paramref name="sql"/> once per entry of <paramref name="binds"/> in one
        /// transaction: all of them land or none do, and they share a single commit.
        /// </summary>
        void NonQueryBatch(string sql, IEnumerable<Action<DbCommand>> binds);
        IEnumerable<T> Query<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null);
        T? QueryOne<T>(string sql, Func<DbDataReader, T> map, Action<DbCommand>? bind = null);

        /// <summary>
        /// Runs <paramref name="work"/> on one connection in one transaction: every statement it
        /// makes through the <see cref="IDatabase"/> it is handed lands, or none do if it throws.
        /// Use that argument, not this database, inside <paramref name="work"/> — a second
        /// connection would wait on the transaction's write lock.
        /// </summary>
        void InTransaction(Action<IDatabase> work);
    }
}
