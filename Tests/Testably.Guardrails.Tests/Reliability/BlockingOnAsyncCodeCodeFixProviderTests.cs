using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Reliability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Reliability;

public sealed class BlockingOnAsyncCodeCodeFixProviderTests
{
	[Test]
	[Arguments("number.[|Result|];", "await number;")]
	[Arguments("number.[|Result|].ToString();", "(await number).ToString();")]
	[Arguments("text.[|Result|]?.ToString();", "(await text)?.ToString();")]
	[Arguments("text.[|Result|][0];", "(await text)[0];")]
	[Arguments("text.[|Result|]!;", "(await text)!;")]
	[Arguments("action.[|Result|]();", "(await action)();")]
	[Arguments("1 + number.[|Result|];", "1 + await number;")]
	[Arguments("number.[|Result|] + number.[|Result|] + number.[|Result|];",
		"await number + await number + await number;")]
	[Arguments("Task.FromResult(new ValueTask<int>(number.[|Result|])).GetAwaiter();",
		"Task.FromResult(new ValueTask<int>(await number)).GetAwaiter();")]
	[Arguments("new ValueTask<int>(number.[|Result|]).[|Result|];", "await new ValueTask<int>(await number);")]
	[Arguments("number.GetAwaiter().[|GetResult|]();", "await number;")]
	[Arguments("number.ConfigureAwait(false).GetAwaiter().[|GetResult|]();", "await number.ConfigureAwait(false);")]
	public async Task WhenAsync_ShouldAwait(string expression, string expected)
	{
		string Create(string value)
			=> $$"""
			     using System;
			     using System.Threading.Tasks;

			     class MyClass
			     {
			     	async Task MyMethod(ValueTask<int> number, ValueTask<string> text, ValueTask<Func<int>> action)
			     	{
			     		await Task.Yield();
			     		object value = {{value}}
			     	}
			     }
			     """;

		await CodeFixVerifier<BlockingOnAsyncCodeAnalyzer, BlockingOnAsyncCodeCodeFixProvider>
			.VerifyAsync(Create(expression), Create(expected));
	}

	[Test]
	public async Task WhenAsyncLambdaOrLocalFunction_ShouldAwait()
		=> await CodeFixVerifier<BlockingOnAsyncCodeAnalyzer, BlockingOnAsyncCodeCodeFixProvider>.VerifyAsync(
			"""
			using System;
			using System.Threading.Tasks;

			class MyClass
			{
				void MyMethod(Task task)
				{
					Action action = async () => task.[|Wait|]();
					async void Local() => task.[|Wait|]();
				}
			}
			""",
			"""
			using System;
			using System.Threading.Tasks;

			class MyClass
			{
				void MyMethod(Task task)
				{
					Action action = async () => await task;
					async void Local() => await task;
				}
			}
			""");

	[Test]
	[Arguments("void MyMethod(Task task) => task.[|Wait|]();")]
	[Arguments("async Task MyMethod(ValueTask<int> task) { Func<int> function = () => task.[|Result|]; }")]
	[Arguments("async Task MyMethod(ValueTask<int> task) { lock (this) { int value = task.[|Result|]; } }")]
	[Arguments("async Task MyMethod(ValueTask<int> task) { try { } catch when (task.[|Result|] > 1) { } }")]
	[Arguments("async void MyMethod(Task task) => task.[|Wait|](1);")]
	[Arguments("async void MyMethod(Task task) => Task.[|WaitAll|](task);")]
	[Arguments("async void MyMethod(MyClass other) { int? value = other?.Number.[|Result|]; }")]
	[Arguments("async void MyMethod(Task<int> task) { int? value = task?.[|Result|]; }")]
	[Arguments("async Task MyMethod(ValueTask<int> task) { var x = from a in new[] { 1 } select a + task.[|Result|]; }")]
	[Arguments("async void MyMethod(Task task) { var awaiter = task.GetAwaiter(); awaiter.[|GetResult|](); }")]
	public async Task WhenAwaitIsNotPossible_ShouldNotBeFixed(string member)
		=> await CodeFixVerifier<BlockingOnAsyncCodeAnalyzer, BlockingOnAsyncCodeCodeFixProvider>.VerifyNoFixAsync(
			$$"""
			  using System;
			  using System.Linq;
			  using System.Threading.Tasks;

			  class MyClass
			  {
			  	public Task<int> Number;
			  	{{member}}
			  }
			  """);
}
