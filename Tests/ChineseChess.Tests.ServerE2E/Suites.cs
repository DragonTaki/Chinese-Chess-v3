using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace ChineseChess.Tests.ServerE2E
{
    public sealed class ServerProtocolSuite
    {
        [Fact]
        [Trait("Category", "Server")]
        public async Task Checks()
        {
            string directory = Path.Combine(TestPaths.Repository, "Tests", "ChineseChess.Tests.ServerE2E");
            var start = new ProcessStartInfo("bash")
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add(Path.Combine(directory, "run.sh"));
            start.Environment["DOTNET_ROLL_FORWARD"] = "Major";
            using var process = Process.Start(start);
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            Task<string> errors = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0,
                $"run.sh exited with {process.ExitCode}.\n{await output}\n{await errors}");
        }
    }
}
