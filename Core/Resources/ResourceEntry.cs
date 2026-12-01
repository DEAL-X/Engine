namespace MiMFa.Core.Resources
{
    public class ResourceEntry : IResourceEntry
    {
        public string Path => !IsFile && IsFolder ? _Path + System.IO.Path.DirectorySeparatorChar : _Path;
        private string _Path;
        public bool IsFile { get; }
        public bool IsFolder { get; }
        public string FullName => System.IO.Path.GetFileName(_Path);
        public string Name => System.IO.Path.GetFileNameWithoutExtension(_Path);
        public string Extension => System.IO.Path.GetExtension(_Path);
        public string Directory => System.IO.Path.GetDirectoryName(_Path) + System.IO.Path.DirectorySeparatorChar;
        public string Root => System.IO.Path.GetPathRoot(_Path);

        public ResourceEntry(string path, bool? isFile = null, bool? isFolder = null)
        {
            _Path = (path??"").TrimEnd('/','\\');
            IsFile = isFile?? System.IO.File.Exists(path);
            IsFolder = isFolder?? System.IO.Directory.Exists(path);
        }
    }
}
