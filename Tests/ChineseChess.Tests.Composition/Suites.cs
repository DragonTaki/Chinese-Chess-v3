using Xunit;

namespace ChineseChess.Tests.Composition
{
    public sealed class CompositionSuite
    {
        [Fact]
        [Trait("Category", "Fast")]
        public void Checks() => SuiteRunner.Run(() => global::Program.Run(new[] { TestPaths.Repository }));
    }
}
