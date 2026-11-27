using System.Threading.Tasks;
using Xunit;

namespace ChineseChess.Tests.Lan
{
    public sealed class LanSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public Task Checks() => SuiteRunner.RunAsync(global::Program.Run);
    }
}
