using System;
using System.IO;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public class NotificationStore
    {
        private readonly JavaScriptSerializer _serializer;
        private readonly string _path;

        public NotificationStore(string statePath)
        {
            _serializer = new JavaScriptSerializer();
            _serializer.MaxJsonLength = int.MaxValue;
            string directory = string.IsNullOrEmpty(statePath)
                ? AppDomain.CurrentDomain.BaseDirectory
                : Path.GetDirectoryName(statePath);
            if (string.IsNullOrEmpty(directory)) directory = AppDomain.CurrentDomain.BaseDirectory;
            _path = Path.Combine(directory, "notifications.json");
        }

        public string FilePath
        {
            get { return _path; }
        }

        public NotificationBook Load()
        {
            if (!File.Exists(_path)) return new NotificationBook();
            try
            {
                string json = File.ReadAllText(_path);
                NotificationBook book = _serializer.Deserialize<NotificationBook>(json);
                if (book == null) book = new NotificationBook();
                book.NormalizeForLoad();
                return book;
            }
            catch (Exception ex)
            {
                TryBackupCorruptFile(ex);
                return new NotificationBook();
            }
        }

        public void Save(NotificationBook book)
        {
            if (book == null) throw new ArgumentNullException("book");
            book.UpdatedAt = DateTime.Now;
            book.PrepareForSave();
            string directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temp = _path + ".tmp";
            File.WriteAllText(temp, _serializer.Serialize(book));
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
            }
        }
    }
}
