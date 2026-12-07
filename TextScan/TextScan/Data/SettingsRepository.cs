using System.Data.Common;
using TextScan.Models;

namespace TextScan.Data
{
    public class SettingsRepository
    {
        private readonly IConnectionFactory _factory;

        public SettingsRepository(IConnectionFactory factory)
        {
            _factory = factory;
        }

        public AppSettings Load(AppSettings defaults)
        {
            return new AppSettings
            {
                TesseractPath = Get("TesseractPath", defaults.TesseractPath),
                DefaultLanguage = Get("DefaultLanguage", defaults.DefaultLanguage),
                AutoSaveToHistory = Get("AutoSaveToHistory", defaults.AutoSaveToHistory ? "1" : "0") == "1"
            };
        }

        public void Save(AppSettings settings)
        {
            Set("TesseractPath", settings.TesseractPath);
            Set("DefaultLanguage", settings.DefaultLanguage);
            Set("AutoSaveToHistory", settings.AutoSaveToHistory ? "1" : "0");
        }

        private string Get(string key, string defaultValue)
        {
            using (DbConnection connection = _factory.Open())
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT Value FROM Settings WHERE Key = @key";
                command.AddParameter("@key", key);
                object value = command.ExecuteScalar();
                return value == null || value is System.DBNull ? defaultValue : (string)value;
            }
        }

        private void Set(string key, string value)
        {
            using (DbConnection connection = _factory.Open())
            using (DbCommand command = connection.CreateCommand())
            {
                command.CommandText = "INSERT INTO Settings (Key, Value) VALUES (@key, @value) " +
                                      "ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value";
                command.AddParameter("@key", key);
                command.AddParameter("@value", value);
                command.ExecuteNonQuery();
            }
        }
    }
}
