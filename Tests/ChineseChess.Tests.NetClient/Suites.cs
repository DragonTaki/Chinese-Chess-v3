using System.Threading.Tasks;
using Xunit;

namespace ChineseChess.Tests.NetClient
{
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
