using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace TextScan.Data
{
    public class SqliteConnectionFactory : IConnectionFactory
    {
        private readonly string _connectionString;

        public SqliteConnectionFactory(string databasePath)
        {
            _connectionString = "Data Source=" + databasePath;
        }

        public DbConnection Open()
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();
            using (DbCommand pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA foreign_keys = ON;";
                pragma.ExecuteNonQuery();
            }
            return connection;
        }
    }
}
