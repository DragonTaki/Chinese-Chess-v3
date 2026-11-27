using System;
using System.IO;

internal static class TestPaths
{
    public static string Repository { get; } = FindRepository();

    private static string FindRepository()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Chinese-Chess-v3.sln")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot locate Chinese-Chess-v3.sln above the test output directory.");
    }
}
