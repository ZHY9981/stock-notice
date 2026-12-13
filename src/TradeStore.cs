using System;
using System.IO;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public class TradeStore
    {
        private readonly JavaScriptSerializer _serializer;
        private readonly string _path;

        public TradeStore(string statePath)
        {
            _serializer = new JavaScriptSerializer();
            _serializer.MaxJsonLength = int.MaxValue;

            string directory = string.IsNullOrEmpty(statePath)
                ? AppDomain.CurrentDomain.BaseDirectory
                : Path.GetDirectoryName(statePath);
            if (string.IsNullOrEmpty(directory)) directory = AppDomain.CurrentDomain.BaseDirectory;
            _path = Path.Combine(directory, "trades.json");
        }

        public string FilePath
        {
            get { return _path; }
        }

        public TradeBook Load()
        {
            if (!File.Exists(_path)) return new TradeBook();
            try
            {
                string json = File.ReadAllText(_path);
                TradeBook book = _serializer.Deserialize<TradeBook>(json);
                if (book == null) book = new TradeBook();
                book.NormalizeForLoad();
                return book;
            }
            catch (Exception ex)
            {
                TryBackupCorruptFile(ex);
                return new TradeBook();
            }
        }

        public void Save(TradeBook book)
        {
            if (book == null) throw new ArgumentNullException("book");
            book.Normalize();
            book.UpdatedAt = DateTime.Now;
            book.PrepareForSave();

            string directory = System.IO.Path.GetDirectoryName(_path);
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

        private void TryBackupCorruptFile(Exception ex)
        {
            try
            {
                if (!File.Exists(_path)) return;
                string backup = _path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                File.Copy(_path, backup, true);
                File.WriteAllText(_path + ".error.txt", ex.ToString());
            }
            catch
            {
                // A corrupt trade file must not prevent the monitor from starting.
            }
        }
    }
}
