using System.Data.Common;

namespace TextScan.Data
{\
    public interface IConnectionFactory
    {
        DbConnection Open();
    }
    \
    public class DatabaseInitializer
    {
        private readonly IConnectionFactory _factory;

        public DatabaseInitializer(IConnectionFactory factory)
        {
            _factory = factory;
        }

        public void EnsureCreated()
        {
            const string schema = @"
CREATE TABLE IF NOT EXISTS Documents (
    Id                INTEGER PRIMARY KEY AUTOINCREMENT,
    FileName          TEXT    NOT NULL,
    SourcePath        TEXT,
    Language          TEXT    NOT NULL,
    CreatedAt         TEXT    NOT NULL,
    RawText           TEXT    NOT NULL,
    ProcessedText     TEXT    NOT NULL,
    AverageConfidence REAL    NOT NULL DEFAULT 0,
    WordCount         INTEGER NOT NULL DEFAULT 0,
    ProcessingMs      INTEGER NOT NULL DEFAULT 0
);
CREATE TABLE IF NOT EXISTS Entities (
    Id         INTEGER PRIMARY KEY AUTOINCREMENT,
    DocumentId INTEGER NOT NULL REFERENCES Documents(Id) ON DELETE CASCADE,
    Type       INTEGER NOT NULL,
    Value      TEXT    NOT NULL,
    Position   INTEGER NOT NULL,
    IsValid    INTEGER NOT NULL DEFAULT 1
);
CREATE INDEX IF NOT EXISTS IX_Entities_Document ON Entities(DocumentId);
CREATE INDEX IF NOT EXISTS IX_Documents_Created ON Documents(CreatedAt);
CREATE TABLE IF NOT EXISTS Settings (
    Key   TEXT PRIMARY KEY,
    Value TEXT
);";
            using (DbConnection connection = _factory.Open())
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = schema;
                command.ExecuteNonQuery();
            }
        }
    }

    internal static class DbExtensions
    {
        public static void AddParameter(this DbCommand command, string name, object value)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? System.DBNull.Value;
            command.Parameters.Add(parameter);
        }
    }
}
