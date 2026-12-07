using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Globalization;
using TextScan.Models;

namespace TextScan.Data
{
    public interface IDocumentRepository
    {
        long Add(DocumentRecord document);
        void UpdateText(long id, string processedText, IList<ExtractedEntity> entities);
        DocumentRecord GetById(long id);
        List<DocumentRecord> Find(string searchText);
        void Delete(long id);
        int Count();
    }

    public class DocumentRepository : IDocumentRepository
    {
        private const string DateFormat = "yyyy-MM-dd HH:mm:ss";
        private readonly IConnectionFactory _factory;

        public DocumentRepository(IConnectionFactory factory)
        {
            _factory = factory;
        }

        public long Add(DocumentRecord document)
        {
            if (document == null) throw new ArgumentNullException("document");

            using (DbConnection connection = _factory.Open())
            using (DbTransaction transaction = connection.BeginTransaction())
            {
                long id;
                using (DbCommand command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText =
                        "INSERT INTO Documents (FileName, SourcePath, Language, CreatedAt, RawText, ProcessedText, " +
                        "AverageConfidence, WordCount, ProcessingMs) VALUES (@name, @path, @lang, @created, @raw, " +
                        "@processed, @conf, @words, @ms); SELECT last_insert_rowid();";
                    command.AddParameter("@name", document.FileName);
                    command.AddParameter("@path", document.SourcePath);
                    command.AddParameter("@lang", document.Language);
                    command.AddParameter("@created", document.CreatedAt.ToString(DateFormat, CultureInfo.InvariantCulture));
                    command.AddParameter("@raw", document.RawText ?? string.Empty);
                    command.AddParameter("@processed", document.ProcessedText ?? string.Empty);
                    command.AddParameter("@conf", document.AverageConfidence);
                    command.AddParameter("@words", document.WordCount);
                    command.AddParameter("@ms", document.ProcessingMs);
                    id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
                }

                InsertEntities(connection, transaction, id, document.Entities);
                transaction.Commit();

                document.Id = id;
                return id;
            }
        }

        public void UpdateText(long id, string processedText, IList<ExtractedEntity> entities)
        {
            using (DbConnection connection = _factory.Open())
            using (DbTransaction transaction = connection.BeginTransaction())
            {
                using (DbCommand command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "UPDATE Documents SET ProcessedText = @text, WordCount = @words WHERE Id = @id;" +
                                          "DELETE FROM Entities WHERE DocumentId = @id;";
                    command.AddParameter("@text", processedText ?? string.Empty);
                    command.AddParameter("@words", Services.TextPostProcessor.CountWords(processedText));
                    command.AddParameter("@id", id);
                    command.ExecuteNonQuery();
                }
                InsertEntities(connection, transaction, id, entities);
                transaction.Commit();
            }
        }

        public DocumentRecord GetById(long id)
        {
            using (DbConnection connection = _factory.Open())
            {
                DocumentRecord document = null;
                using (DbCommand command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT * FROM Documents WHERE Id = @id";
                    command.AddParameter("@id", id);
                    using (DbDataReader reader = command.ExecuteReader())
                    {
                        if (reader.Read()) document = MapDocument(reader, true);
                    }
                }
                if (document == null) return null;

                using (DbCommand command = connection.CreateCommand())
                {
                    command.CommandText = "SELECT Id, DocumentId, Type, Value, Position, IsValid FROM Entities " +
                                          "WHERE DocumentId = @id ORDER BY Position";
                    command.AddParameter("@id", id);
                    using (DbDataReader reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            document.Entities.Add(new ExtractedEntity
                            {
                                Id = reader.GetInt64(0),
                                DocumentId = reader.GetInt64(1),
                                Type = (EntityType)reader.GetInt32(2),
                                Value = reader.GetString(3),
                                Position = reader.GetInt32(4),
                                IsValid = reader.GetInt32(5) != 0
                            });
                        }
                    }
                }
                return document;
            }
        }

        public List<DocumentRecord> Find(string searchText)
        {
            var result = new List<DocumentRecord>();
            using (DbConnection connection = _factory.Open())
            using (DbCommand command = connection.CreateCommand())
            {
                string sql = "SELECT Id, FileName, SourcePath, Language, CreatedAt, AverageConfidence, WordCount, " +
                             "ProcessingMs FROM Documents";
                if (!string.IsNullOrWhiteSpace(searchText))
                {
                    sql += " WHERE FileName LIKE @q OR ProcessedText LIKE @q";
                    command.AddParameter("@q", "%" + searchText.Trim() + "%");
                }
                command.CommandText = sql + " ORDER BY CreatedAt DESC, Id DESC";
                using (DbDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read()) result.Add(MapDocument(reader, false));
                }
            }
            return result;
        }

        public void Delete(long id)
        {
            using (DbConnection connection = _factory.Open())
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = "DELETE FROM Documents WHERE Id = @id";
                command.AddParameter("@id", id);
                command.ExecuteNonQuery();
            }
        }

        public int Count()
        {
            using (DbConnection connection = _factory.Open())
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT COUNT(*) FROM Documents";
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static void InsertEntities(DbConnection connection, DbTransaction transaction, long documentId,
            IList<ExtractedEntity> entities)
        {
            if (entities == null) return;
            foreach (ExtractedEntity entity in entities)
            {
                using (DbCommand command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "INSERT INTO Entities (DocumentId, Type, Value, Position, IsValid) " +
                                          "VALUES (@doc, @type, @value, @pos, @valid)";
                    command.AddParameter("@doc", documentId);
                    command.AddParameter("@type", (int)entity.Type);
                    command.AddParameter("@value", entity.Value);
                    command.AddParameter("@pos", entity.Position);
                    command.AddParameter("@valid", entity.IsValid ? 1 : 0);
                    command.ExecuteNonQuery();
                }
                entity.DocumentId = documentId;
            }
        }

        private static DocumentRecord MapDocument(DbDataReader reader, bool withText)
        {
            var document = new DocumentRecord
            {
                Id = Convert.ToInt64(reader["Id"], CultureInfo.InvariantCulture),
                FileName = Convert.ToString(reader["FileName"], CultureInfo.InvariantCulture),
                SourcePath = reader["SourcePath"] as string,
                Language = Convert.ToString(reader["Language"], CultureInfo.InvariantCulture),
                CreatedAt = DateTime.ParseExact(Convert.ToString(reader["CreatedAt"], CultureInfo.InvariantCulture),
                    DateFormat, CultureInfo.InvariantCulture),
                AverageConfidence = Convert.ToDouble(reader["AverageConfidence"], CultureInfo.InvariantCulture),
                WordCount = Convert.ToInt32(reader["WordCount"], CultureInfo.InvariantCulture),
                ProcessingMs = Convert.ToInt64(reader["ProcessingMs"], CultureInfo.InvariantCulture)
            };
            if (withText)
            {
                document.RawText = Convert.ToString(reader["RawText"], CultureInfo.InvariantCulture);
                document.ProcessedText = Convert.ToString(reader["ProcessedText"], CultureInfo.InvariantCulture);
            }
            return document;
        }
    }
}
