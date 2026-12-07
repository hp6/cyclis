using System;
using System.IO;
using Cyclis.Game;

namespace Cyclis.Desktop
{
    sealed class FileScoreStore : IScoreStore
    {
        readonly string _folder;

        public FileScoreStore(string folder = null) =>
            _folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "Cyclis");

        string PathOf(string key) => Path.Combine(_folder, key + ".txt"); // scores.txt, name.txt

        public string Load(string key)
        {
            string path = PathOf(key);
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Report(e); return null; }
        }

        public void Save(string key, string text)
        {
            string path = PathOf(key);
            try
            {
                Directory.CreateDirectory(_folder);
                File.WriteAllText(path + ".new", text); // a crash while writing cannot damage the old file
                File.Move(path + ".new", path, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Report(e); }
        }

        static void Report(Exception e) => Console.Error.WriteLine("Saved data: " + e.Message);
    }
}
