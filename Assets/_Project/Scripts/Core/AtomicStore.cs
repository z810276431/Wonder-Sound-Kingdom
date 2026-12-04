using System;
using System.IO;
using System.Text;

namespace WonderSound.Core
{
    public sealed class UnsupportedSaveVersionException : Exception { public UnsupportedSaveVersionException() : base("This save requires a newer game.") { } }

    // Serialization belongs to the host. This storage policy is also tested outside Unity.
    public sealed class AtomicStore<T> where T : class, new()
    {
        private readonly string path;
        private readonly Func<T, string> encode;
        private readonly Func<string, T> decode;
        private readonly Action<T> validate;
        public bool Recovered { get; private set; }
        public AtomicStore(string path, Func<T, string> encode, Func<string, T> decode, Action<T> validate)
        {
            this.path = path; this.encode = encode; this.decode = decode; this.validate = validate;
        }
        public T Load()
        {
            Recovered = false;
            T value;
            if (TryLoad(path, out value)) return value;
            if (File.Exists(path)) Recovered = true;
            if (TryLoad(path + ".bak", out value)) { Recovered = true; return value; }
            return new T();
        }
        private bool TryLoad(string source, out T value)
        {
            value = null;
            if (!File.Exists(source)) return false;
            try
            {
                value = decode(File.ReadAllText(source, Encoding.UTF8));
                if (value == null) return false;
                validate(value);
                return true;
            }
            catch (Exception ex)
            {
                if (ex is OutOfMemoryException || ex is UnsupportedSaveVersionException) throw;
                return false;
            }
        }
        public void Save(T value)
        {
            validate(value);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string temporary = path + ".tmp";
            byte[] bytes = Encoding.UTF8.GetBytes(encode(value));
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            { stream.Write(bytes, 0, bytes.Length); stream.Flush(true); }
            T old;
            if (File.Exists(path))
            {
                // A corrupt primary must never replace the last valid backup.
                string backup = TryLoad(path, out old) ? path + ".bak" : null;
                File.Replace(temporary, path, backup);
            }
            else File.Move(temporary, path);
        }
    }
}
