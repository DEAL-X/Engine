using MiMFa.Core.Resources;

internal static class Program
{
    private static int Main()
    {
        var originalDirectory = Directory.GetCurrentDirectory();
        var sandbox = Path.Combine(Path.GetTempPath(), "deal-resource-path-tests-" + Guid.NewGuid().ToString("N"));
        var appRoot = Path.Combine(sandbox, "application");
        var processDirectory = Path.Combine(sandbox, "process");
        var sourceDirectory = Path.Combine(appRoot, "scripts", "nested");
        Directory.CreateDirectory(sourceDirectory);
        Directory.CreateDirectory(processDirectory);

        try
        {
            Directory.SetCurrentDirectory(processDirectory);
            var sourceFile = Path.Combine(sourceDirectory, "main.djs");
            File.WriteAllText(sourceFile, "// test source");

            var resource = new ResourceProvider
            {
                ApplicationDirectory = appRoot
            };
            // CurrentDirectory is derived from the active source path; it is intentionally read-only.
            resource.PushPath(sourceFile);

            AssertEqual(Path.Combine(appRoot, "lib", "file"), resource.Normalize("/lib/file"), "single-slash application-root-relative");
            AssertEqual(Path.Combine(processDirectory, "lib", "file"), resource.Normalize("lib/file"), "plain process-working-directory-relative");
            AssertEqual(Path.Combine(sourceDirectory, "lib", "file"), resource.Normalize("./lib/file"), "dot-relative without explicit base");
            AssertEqual(Path.Combine(appRoot, "scripts", "lib", "file"), resource.Normalize("../lib/file"), "parent-relative without explicit base");
            AssertEqual(Path.Combine(sourceDirectory, "lib", "file"), resource.Normalize("./lib/file", sourceFile), "dot-relative to source file");
            AssertEqual(Path.Combine(appRoot, "scripts", "lib", "file"), resource.Normalize("../lib/file", sourceFile), "parent-relative to source file");
            AssertEqual(Path.Combine(appRoot, "scripts", "shared", "config.json"), resource.Normalize("./shared/config.json", Path.Combine(appRoot, "scripts", "main.djs")), "basePath source-file parent resolution");
            AssertEqual(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "deal", "core"),
                resource.Normalize("~/deal/core"), "user-home-relative address");
            AssertEqual(Path.Combine(processDirectory, "~someone", "deal", "core"),
                resource.Normalize("~someone/deal/core"), "named tilde paths are not home-expanded");
            AssertEqual(Path.Combine(sourceDirectory, "folder with spaces", "資料.txt"),
                resource.Normalize("./folder with spaces/資料.txt", sourceFile), "spaces and Unicode path");
            AssertEqual(Path.Combine(sourceDirectory, "lib", "file"),
                resource.Normalize("./nested/../lib//file", sourceFile), "dot segments and repeated separators");
            AssertEqual(Path.Combine(processDirectory, "lib", "file"),
                resource.Normalize("lib//./file"), "plain paths remain process-relative after normalization");
            string sourceFileUri = new Uri(sourceFile).AbsoluteUri;
            if (!resource.IsAbsolute(sourceFileUri))
                throw new InvalidOperationException("An explicit file URI must be recognized as absolute.");
            AssertEqual(Path.GetFullPath(sourceFile), resource.Normalize(sourceFileUri),
                "explicit file URI remains an absolute local path");
            bool invalidFileUriRejected = false;
            try { resource.Normalize("file://[invalid"); }
            catch (UriFormatException) { invalidFileUriRejected = true; }
            if (!invalidFileUriRejected)
                throw new InvalidOperationException("Malformed file URIs must be rejected explicitly.");
            Directory.SetCurrentDirectory(appRoot);
            AssertEqual(Path.Combine(sourceDirectory, "lib", "file"),
                resource.Normalize("./lib/file", sourceFile), "source-relative path is independent of working-directory changes");
            Directory.SetCurrentDirectory(processDirectory);

            const string drivePath = @"C:\Projects\DEAL";
            const string uncPath = @"\\server\share\project";
            if (!resource.IsAbsolute(drivePath) || !resource.IsAbsolute(uncPath))
                throw new InvalidOperationException("Windows drive and UNC paths must be recognized as absolute.");
            AssertEqual(OperatingSystem.IsWindows() ? Path.GetFullPath(drivePath) : drivePath,
                resource.Normalize(drivePath), "Windows drive absolute path is preserved");
            AssertEqual(OperatingSystem.IsWindows() ? Path.GetFullPath(uncPath) : uncPath,
                resource.Normalize(uncPath), "Windows UNC absolute path is preserved");

            Console.WriteLine("Resource path regression tests: PASS");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            try { Directory.Delete(sandbox, true); } catch { }
        }
    }

    private static void AssertEqual(string expected, string actual, string scenario)
    {
        expected = Path.GetFullPath(expected);
        actual = Path.GetFullPath(actual);
        if (!string.Equals(expected, actual, OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal))
            throw new InvalidOperationException($"{scenario} failed. Expected '{expected}', got '{actual}'.");
        Console.WriteLine("PASS " + scenario);
    }
}