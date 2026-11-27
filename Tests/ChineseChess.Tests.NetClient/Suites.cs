using System.Threading.Tasks;
using Xunit;

namespace ChineseChess.Tests.NetClient
{
    public sealed class HistorySuite
    {
        [Fact]
        public void Checks() => SessionChecks.CheckHistoryBatches(
            (name, passed, detail) => Assert.True(passed, name + " " + detail));
    }

    public sealed class NetworkSuite
    {
        [Fact]
        [Trait("Category", "Server")]
        public Task Checks() => SuiteRunner.RunAsync(() => global::Program.Run(false));
    }

    public sealed class SessionSuite
    {
        [Fact]
        [Trait("Category", "Server")]
        public Task Checks() => SuiteRunner.RunAsync(() => global::Program.Run(true));
    }
}
