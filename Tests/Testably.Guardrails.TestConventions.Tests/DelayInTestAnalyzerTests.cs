using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class DelayInTestAnalyzerTests
{
	[Test]
	[Arguments("await [|Task.Delay(10)|];")]
	[Arguments("await [|Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None)|];")]
	[Arguments("[|Thread.Sleep(10)|];")]
	[Arguments("[|Thread.Sleep(TimeSpan.Zero)|];")]
	[Arguments("Func<Task> act = async () => await [|Task.Delay(10)|];")]
	[Arguments("async Task Act() => await [|Task.Delay(10)|];")]
	[Arguments("await Task.WhenAny([|Task.Delay(10)|], [|Task.Delay(20)|]);")]
	[Arguments("await Task.WhenAll(Task.CompletedTask, [|Task.Delay(10)|]);")]
	[Arguments("_ = [|Task.Delay(10)|].ContinueWith(_ => { });")]
	[Arguments("for (int i = 0; i < 10; i++) { await [|Task.Delay(10)|]; }")]
	[Arguments("while (DateTime.Now.Year < 1) { Func<Task> act = () => [|Task.Delay(10)|]; }")]
	[Arguments("while (DateTime.Now.Year < 1) { Task Act() => [|Task.Delay(10)|]; }")]
	public async Task WhenTestWaits_ShouldBeReported(string statement)
		=> await AnalyzerVerifier<DelayInTestAnalyzer>.VerifyAsync(
			$"class MyTests {{ [Test] public async Task MyTest() {{ {statement} }} }}");

	[Test]
	public async Task WhenTestWaits_ShouldReportTheMethodAndTheTest()
		=> await AnalyzerVerifier<DelayInTestAnalyzer>.VerifyAsync(
			"class MyTests { [Test] public void MyTest() { {|#0:Thread.Sleep(10)|}; } }",
			expected: new DiagnosticResult(DiagnosticDescriptors.DelayInTest)
				.WithLocation(0)
				.WithArguments("Thread.Sleep", "MyTest"));

	[Test]
	[Arguments("[Test] public Task MyTest() => Task.Delay(TimeSpan.FromSeconds(1), TimeProvider.System);")]
	[Arguments("[Test] public Task MyTest() => Task.Delay(-1, CancellationToken.None);")]
	[Arguments("[Test] public Task MyTest() => Task.Delay(Timeout.Infinite);")]
	[Arguments("[Test] public Task MyTest() => Task.Delay(Timeout.InfiniteTimeSpan);")]
	[Arguments("[Test] public Task MyTest() => Task.WhenAny(Task.CompletedTask, Task.Delay(1));")]
	[Arguments("[Test] public Task MyTest() => Task.WhenAny(Task.Delay(1), Task.Run(() => { }));")]
	[Arguments("[Test] public async Task MyTest() { while (DateTime.Now.Year < 1) { await Task.Delay(1); } }")]
	[Arguments("[Test] public void MyTest() { do { Thread.Sleep(1); } while (DateTime.Now.Year < 1); }")]
	[Arguments("[Test] public Task MyTest() => Other.Task.Delay(1);")]
	[Arguments("[Test] public void MyTest() => Other.Thread.Sleep(1);")]
	[Arguments("[Test] public async Task MyTest() => await Task.Yield();")]
	[Arguments("public Task Helper() => Task.Delay(1);")]
	[Arguments("private Task _field = Task.Delay(1);")]
	public async Task WhenTestDoesNotWait_ShouldNotBeReported(string member)
		=> await AnalyzerVerifier<DelayInTestAnalyzer>.VerifyAsync(
			$$"""
			  class MyTests { {{member}} }
			  namespace Other
			  {
			  	static class Task { public static System.Threading.Tasks.Task Delay(int x) => null; }
			  	static class Thread { public static void Sleep(int x) { } }
			  }
			  """);
}
