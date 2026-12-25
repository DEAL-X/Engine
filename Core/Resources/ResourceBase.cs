using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MiMFa.Core.Resources
{
    public abstract class ResourceBase : IResourceProvider
    {
        public string DefaultName { get; set; } = ".";
        public string DefaultExtension { get; set; } = ".deal";
        public string DefaultFullName => DefaultName + DefaultExtension;
        public string DirectorySeparator => Path.DirectorySeparatorChar+"";

        public Stack<string> PathStack = new Stack<string>();
        public string PushPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) path = null;
            else if (Uri.TryCreate(path, UriKind.Absolute, out var address))
            {
                if (address.IsFile) path = Path.GetFullPath(address.LocalPath);
                else if (!string.IsNullOrEmpty(address.Scheme) && address.Scheme.Length > 1)
                    path = null;
            }
            else if (Path.IsPathRooted(path)) path = Path.GetFullPath(path);
            else path = Normalize(path);
            PathStack.Push(path);
            return path;
        }
        public string PopPath()
        {
            return PathStack.Pop();
        }

        public string CurrentPath => PathStack.FirstOrDefault();
        /// <summary>The directory of the source file currently being compiled or executed.</summary>
        public string CurrentDirectory { 
            get
            {
                if (string.IsNullOrWhiteSpace(CurrentPath)) return null;
                var directory = Path.GetDirectoryName(CurrentPath);
                if (!string.IsNullOrWhiteSpace(directory)) return Path.GetFullPath(directory) + Path.DirectorySeparatorChar;
                return null;
            }
        }
        /// <summary>The stable application root used by addresses beginning with a single slash.</summary>
        public string ApplicationDirectory
        {
            get => applicationDirectory ?? CurrentDirectory;
            set => applicationDirectory = EnsureTrailingSeparator(
                string.IsNullOrWhiteSpace(value) ? Directory.GetCurrentDirectory() : value);
        }
        private string applicationDirectory;
        public string TempDirectory { get; set; }

        public ResourceBase(string initialDirectory = null)
        {
            initialDirectory = EnsureTrailingSeparator(
                string.IsNullOrWhiteSpace(initialDirectory) ? Directory.GetCurrentDirectory() : initialDirectory);
            applicationDirectory = initialDirectory;
            TempDirectory = Path.Combine(initialDirectory, "temporary") + Path.DirectorySeparatorChar;
        }

        /// <summary>
        /// Returns true for fully qualified drive and UNC paths. A single leading slash is
        /// intentionally reserved for an application-root-relative address.
        /// </summary>
        public virtual bool IsAbsolute(string path) =>
            !string.IsNullOrEmpty(path) &&
            (IsDriveAbsolute(path) || IsUncAbsolute(path) ||
             (path.StartsWith("file:", StringComparison.OrdinalIgnoreCase) &&
              Uri.TryCreate(path, UriKind.Absolute, out var fileUri) && fileUri.IsFile));

        /// <summary>
        /// Resolves local resource addresses using the DEAL path contract:
        /// /x is application-root-relative; ./x and ../x are source-relative;
        /// x is process-working-directory-relative; ~/x is user-home-relative.
        /// </summary>
        public virtual string Normalize(string path, string basePath = null)
        {
            if (string.IsNullOrEmpty(path)) return path;

            // File URIs are an explicit, unambiguous representation for absolute local
            // paths (particularly POSIX paths, where a leading slash is reserved by DEAL).
            if (path.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                if (!Uri.TryCreate(path, UriKind.Absolute, out var fileUri) || !fileUri.IsFile)
                    throw new UriFormatException($"Invalid local file URI: {path}");
                return Path.GetFullPath(fileUri.LocalPath);
            }

            var normalizedPath = path.Replace('/', Path.DirectorySeparatorChar)
                                     .Replace('\\', Path.DirectorySeparatorChar);

            // Windows drive and backslash-UNC addresses remain Windows addresses even
            // when inspected on a POSIX host. Do not let POSIX Path.GetFullPath prepend
            // the process directory to a foreign-platform absolute path.
            if (IsDriveAbsolute(path) || IsWindowsUncAbsolute(path))
            {
                var windowsPath = path.Replace('/', '\\');
                return Path.DirectorySeparatorChar == '\\'
                    ? Path.GetFullPath(windowsPath)
                    : windowsPath;
            }

            // Other absolute local forms are normalized with the current platform APIs.
            if (IsAbsolute(normalizedPath))
                return Path.GetFullPath(normalizedPath);

            if (IsHomeRelative(normalizedPath))
            {
                var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.GetFullPath(Path.Combine(home, normalizedPath == "~" ? string.Empty : normalizedPath.Substring(2)));
            }

            // A single leading separator means application-root-relative, not volume-rooted.
            if (IsApplicationRootRelative(normalizedPath))
            {
                // On POSIX, a path already emitted by this resolver may itself begin with
                // '/'. Preserve it when it is inside one of our known working roots so
                // repeated normalization remains idempotent.
                if (Path.DirectorySeparatorChar == '/' && IsKnownNativePath(normalizedPath))
                    return Path.GetFullPath(normalizedPath);

                var relative = normalizedPath.TrimStart(Path.DirectorySeparatorChar);
                return Path.GetFullPath(Path.Combine(ApplicationDirectory, relative));
            }

            if (IsDotRelative(normalizedPath))
            {
                var directory = ResolveBaseDirectory(basePath);
                if(normalizedPath == ".")
                    return Path.GetFullPath(Path.Combine(directory, CurrentPath != null?FileName(CurrentPath): DefaultName));
                return Path.GetFullPath(Path.Combine(directory, normalizedPath));
            }

            // Ordinary relative addresses deliberately use the process working directory.
            // This avoids silently changing their meaning while another source file is active.
            return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), normalizedPath));
        }

        public string ResolveBaseDirectory(string basePath)
        {
            if (string.IsNullOrWhiteSpace(basePath))
                return EnsureTrailingSeparator(string.IsNullOrWhiteSpace(CurrentDirectory)
                    ? Directory.GetCurrentDirectory()
                    : CurrentDirectory);

            var hasDirectorySuffix = basePath.EndsWith("/", StringComparison.Ordinal) ||
                                     basePath.EndsWith("\\", StringComparison.Ordinal);
            // basePath is a source/directory locator, so a native POSIX absolute path
            // remains absolute here even though a leading slash in the address argument
            // itself is reserved for application-root resolution.
            var candidate = Path.IsPathRooted(basePath)
                ? Path.GetFullPath(basePath)
                : Normalize(basePath);
            if (hasDirectorySuffix || Directory.Exists(candidate))
                return EnsureTrailingSeparator(candidate);

            var parent = Path.GetDirectoryName(candidate);
            return EnsureTrailingSeparator(string.IsNullOrEmpty(parent) ? ApplicationDirectory : parent);
        }

        private bool IsKnownNativePath(string path)
        {
            return IsWithinDirectory(path, ApplicationDirectory) ||
                   IsWithinDirectory(path, CurrentDirectory) ||
                   IsWithinDirectory(path, Directory.GetCurrentDirectory());
        }
        private static bool IsWithinDirectory(string path, string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) return false;
            var fullPath = Path.GetFullPath(path);
            var fullDirectory = Path.GetFullPath(directory);
            if (string.Equals(fullPath.TrimEnd(Path.DirectorySeparatorChar),
                              fullDirectory.TrimEnd(Path.DirectorySeparatorChar),
                              Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                return true;
            if (!fullDirectory.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                fullDirectory += Path.DirectorySeparatorChar;
            return fullPath.StartsWith(fullDirectory,
                Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }
        private static bool IsDriveAbsolute(string path) =>
            path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' &&
            (path[2] == '/' || path[2] == '\\');
        private static bool IsUncAbsolute(string path) =>
            path.Length >= 3 &&
            (path[0] == '/' || path[0] == '\\') &&
            (path[1] == '/' || path[1] == '\\');
        private static bool IsWindowsUncAbsolute(string path) =>
            path.Length >= 3 && path[0] == '\\' && path[1] == '\\';
        private static bool IsHomeRelative(string path) =>
            path == "~" || path.StartsWith("~/", StringComparison.Ordinal) ||
            path.StartsWith("~\\", StringComparison.Ordinal);
        private static bool IsApplicationRootRelative(string path) =>
            path.Length > 0 && (path[0] == '/' || path[0] == '\\') &&
            (path.Length == 1 || (path[1] != '/' && path[1] != '\\'));
        private static bool IsDotRelative(string path) =>
            path == "." || path == ".." ||
            path.StartsWith("./", StringComparison.Ordinal) ||
            path.StartsWith(".\\", StringComparison.Ordinal) ||
            path.StartsWith("../", StringComparison.Ordinal) ||
            path.StartsWith("..\\", StringComparison.Ordinal);

        private static string EnsureTrailingSeparator(string path)
        {
            var fullPath = Path.GetFullPath(path);
            return fullPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal) ||
                   fullPath.EndsWith(Path.AltDirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullPath
                : fullPath + Path.DirectorySeparatorChar;
        }

        public string Combine(params string[] paths) => Path.Combine(paths ?? Array.Empty<string>());

        public virtual string ParentDirectory(string path) => Path.GetDirectoryName(Normalize(path))+ Path.DirectorySeparatorChar;
        public virtual string DirectoryName(string path) => Path.GetDirectoryName(Normalize(path)).Split(Path.DirectorySeparatorChar).Last();
        public virtual string FileName(string path) => Path.GetFileName(Normalize(path));
        public virtual string Extension(string path) => Path.GetExtension(Normalize(path));

        public abstract IResourceEntry Entity(string path);
        public abstract bool Exists(string path);

        public abstract IEnumerable<string> GetContents(string path, bool recursive = false, Encoding encoding = null);
        public abstract IEnumerable<IResourceEntry> GetFolderContents(string path, bool recursive = false);
        public abstract void SetFolderContents(string path, params string[] files);
        public abstract bool CreateDirectory(string path);

        public abstract byte[] GetFileContents(string path);
        public abstract void SetFileContents(string path, byte[] content);
        public virtual void SetFileContents<T>(string path, T[] content) => SetFileContents(path, content?.Select(value => Convert.ToByte(value, System.Globalization.CultureInfo.InvariantCulture)).ToArray());
        
        public abstract string GetFileText(string path, Encoding encoding = null);
        public abstract void SetFileText(string path, string content, Encoding encoding = null);
        public abstract void PrependFileText(string path, string content, Encoding encoding = null);
        public abstract void AppendFileText(string path, string content, Encoding encoding = null);

        public virtual IEnumerable<string> GetFileLines(string path, Encoding encoding = null)
        {
            return GetFileText(path, encoding).Split('\n', '\r');
        }
        public virtual void SetFileLines<T>(string path, T[] lines, Encoding encoding = null)
            => SetFileLines(path, lines?.Select(line => ReferenceEquals(line, null) ? null : Convert.ToString(line, System.Globalization.CultureInfo.InvariantCulture)), encoding);
        public virtual void SetFileLines(string path, IEnumerable<string> lines, Encoding encoding = null)
        {
            SetFileText(path, string.Join(Environment.NewLine, lines) + Environment.NewLine, encoding);
        }
        public virtual void PrependFileLines<T>(string path, T[] lines, Encoding encoding = null)
            => PrependFileLines(path, lines?.Select(line => ReferenceEquals(line, null) ? null : Convert.ToString(line, System.Globalization.CultureInfo.InvariantCulture)), encoding);
        public virtual void PrependFileLines(string path, IEnumerable<string> lines, Encoding encoding = null)
        {
            PrependFileText(path, string.Join(Environment.NewLine, lines) + Environment.NewLine, encoding);
        }
        public virtual void AppendFileLines<T>(string path, T[] lines, Encoding encoding = null)
            => AppendFileLines(path, lines?.Select(line => ReferenceEquals(line, null) ? null : Convert.ToString(line, System.Globalization.CultureInfo.InvariantCulture)), encoding);
        public virtual void AppendFileLines(string path, IEnumerable<string> lines, Encoding encoding = null)
        {
            AppendFileText(path, string.Join(Environment.NewLine, lines) + Environment.NewLine, encoding);
        }

        public virtual string GetFileLine(string path, int index, Encoding encoding = null)
        {
            if (index >= 0)
            {
                foreach (var item in GetFileLines(path, encoding))
                    if (index-- <= 0) return item;
            }
            else
            {
                foreach (var item in GetFileLines(path, encoding).Reverse())
                    if (index++ >= 0) return item;
            }
            return null;
        }
        public virtual void SetFileLine(string path, int index, string line, Encoding encoding = null)
        {
            var lines = GetFileLines(path, encoding);
            SetFileLines(path, lines.Take(index).Concat(new string[] { line }).Concat(lines.Skip(index)), encoding);
        }
        public virtual void PrependFileLine(string path, string line, Encoding encoding = null)
        {
            PrependFileText(path, line+ Environment.NewLine, encoding);
        }
        public virtual void AppendFileLine(string path, string line, Encoding encoding = null)
        {
            AppendFileText(path, line + Environment.NewLine, encoding);
        }

        public abstract void Move(string source, string destination, bool overwrite = false);
        public abstract void Copy(string source, string destination, bool overwrite = false);
        public abstract void Rename(string path, string newName, bool overwrite = false);
        public abstract void Delete(string path);

    }
}