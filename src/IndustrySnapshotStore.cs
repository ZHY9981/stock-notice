using System;
using System.IO;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public class IndustrySnapshotStore
    {
        private readonly JavaScriptSerializer _serializer;
        private readonly string _path;

        public IndustrySnapshotStore(string statePath)
        {
            _serializer = new JavaScriptSerializer();
            _serializer.MaxJsonLength = int.MaxValue;
            string directory = string.IsNullOrEmpty(statePath)
                ? AppDomain.CurrentDomain.BaseDirectory
                : Path.GetDirectoryName(statePath);
            if (string.IsNullOrEmpty(directory)) directory = AppDomain.CurrentDomain.BaseDirectory;
            _path = Path.Combine(directory, "industry-snapshots.json");
        }

        public string FilePath
        {
            get { return _path; }
        }

        public IndustryHistoryBook Load()
        {
            if (!File.Exists(_path)) return new IndustryHistoryBook();
            try
            {
                IndustryHistoryBook book =
                    _serializer.Deserialize<IndustryHistoryBook>(File.ReadAllText(_path));
                if (book == null) book = new IndustryHistoryBook();
                book.Normalize();
                return book;
            }
            catch (Exception ex)
            {
                AppLogger.Warn("Industry snapshot load failed: " + ex.Message);
                return new IndustryHistoryBook();
            }
        }

        public void Save(IndustryHistoryBook book)
        {
            if (book == null) throw new ArgumentNullException("book");
            book.Normalize();
            book.UpdatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            string directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            string json = _serializer.Serialize(book);
            string temp = _path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(_path))
            {
                string backup = _path + ".bak";
                if (File.Exists(backup)) File.Delete(backup);
                File.Replace(temp, _path, backup);
            }
            else
            {
                File.Move(temp, _path);
            }
        }

        public void Upsert(IndustryMarketSnapshot snapshot, IndustryHistoryBook book)
        {
            if (snapshot == null || book == null) return;
            for (int i = book.Snapshots.Count - 1; i >= 0; i--)
            {
                if (string.Equals(
                    book.Snapshots[i].TradeDate,
                    snapshot.TradeDate,
                    StringComparison.Ordinal))
                {
                    book.Snapshots.RemoveAt(i);
                }
            }
            book.Snapshots.Add(snapshot);
            Save(book);
        }
    }
}
