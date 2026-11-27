using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

internal static class SuiteRunner
{
    public static void Run(Func<int> suite) => RunAsync(() => Task.FromResult(suite())).GetAwaiter().GetResult();

    public static async Task RunAsync(Func<Task<int>> suite)
    {
        TextWriter previous = Console.Out;
        using var output = new StringWriter();
        int failures = 0;
        Exception exception = null;
        Console.SetOut(TextWriter.Synchronized(output));
        try
        {
            failures = await suite();
        }
        catch (Exception error)
        {
            exception = error;
        }
        finally
        {
            Console.SetOut(previous);
        }
        Assert.True(failures == 0 && exception == null,
            $"{failures} failing checks.\n{output}\n{exception}");
    }
}
