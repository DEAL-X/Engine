using System.Collections.Generic;
using System.Text;

namespace MiMFa.Core.Resources
{
    public interface IResourceProvider
    {
        string DirectorySeparator { get; }

        string CurrentPath { get; set; }
        /// <summary>
        /// Active source directory used as the deterministic fallback for dot-relative addresses
        /// when no calling source file is supplied.
        /// </summary>
        string CurrentDirectory { get;}

        /// <summary>
        /// Configured application root used for local addresses beginning with a single slash.
        /// </summary>
        string ApplicationDirectory { get; set; }
        string TempDirectory { get; set; }

        /// <summary>Determines whether an address is an absolute local filesystem address.</summary>
        bool IsAbsolute(string path);

        /// <summary>
        /// Resolves an address using the provider's canonical local or remote addressing rules.
        /// </summary>
        /// <param name="path">The address to resolve.</param>
        /// <param name="basePath">
        /// For local dot-relative addresses, the calling source-file path or source directory.
        /// For URI-aware providers, an HTTP(S) base URL. Unprefixed local paths remain
        /// process-working-directory-relative regardless of this value.
        /// </param>
        string Normalize(string path, string basePath = null);
        string Combine(params string[] paths);

        IResourceEntry Entity(string path);
        bool Exists(string path);
        string ParentDirectory(string path);
        string DirectoryName(string path);
        string FileName(string path);
        string Extension(string path);

        IEnumerable<string> GetContents(string path, bool recursive = false, Encoding encoding = null);
        IEnumerable<IResourceEntry> GetFolderContents(string path, bool recursive = false);
        void SetFolderContents(string path, params string[] files);
        bool CreateDirectory(string path);

        byte[] GetFileContents(string path);
        void SetFileContents(string path, byte[] content);
        void SetFileContents<T>(string path, T[] content);

        string GetFileText(string path, Encoding encoding = null);
        void SetFileText(string path, string text, Encoding encoding = null);
        void PrependFileText(string path, string text, Encoding encoding = null);
        void AppendFileText(string path, string text, Encoding encoding = null);

        IEnumerable<string> GetFileLines(string path, Encoding encoding = null);
        void SetFileLines<T>(string path, T[] lines, Encoding encoding = null);
        void SetFileLines(string path, IEnumerable<string> lines, Encoding encoding = null);
        void PrependFileLines<T>(string path, T[] lines, Encoding encoding = null);
        void PrependFileLines(string path, IEnumerable<string> lines, Encoding encoding = null);
        void AppendFileLines<T>(string path, T[] lines, Encoding encoding = null);
        void AppendFileLines(string path, IEnumerable<string> lines, Encoding encoding = null);
       
        string GetFileLine(string path, int index, Encoding encoding = null);
        void SetFileLine(string path, int index, string line, Encoding encoding = null);
        void PrependFileLine(string path, string line, Encoding encoding = null);
        void AppendFileLine(string path, string line, Encoding encoding = null);

        void Move(string source, string destination, bool overwrite = false);
        void Copy(string source, string destination, bool overwrite = false);
        void Rename(string path, string newName, bool overwrite = false);
        void Delete(string path);
    }
}