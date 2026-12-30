using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class MissingAsyncSuffixAnalyzerTests
{
	[Test]
	[Arguments("Task {|#0:Load|}() => null;")]
	[Arguments("Task<int> {|#0:Load|}() => null;")]
	[Arguments("ValueTask {|#0:Load|}() => default;")]
	[Arguments("ValueTask<int> {|#0:Load|}() => default;")]
	[Arguments("IAsyncEnumerable<int> {|#0:Load|}() => null;")]
	[Arguments("static async Task {|#0:Load|}() => await Task.Yield();")]
	[Arguments("public partial Task {|#0:Load|}(); public partial Task Load() => null;")]
	public async Task WhenSuffixIsMissing_ShouldBeReported(string member)
		=> await Verify(member, new DiagnosticResult(DiagnosticDescriptors.MissingAsyncSuffix)
			.WithLocation(0)
			.WithArguments("Load"));

	[Test]
	[Arguments("Task LoadAsync() => null;")]
	[Arguments("Task<int> GetDelayAsync_ms() => null;")]
	[Arguments("IAsyncEnumerable<int> ToAsyncEnumerable() => null;")]
	[Arguments("int Load() => 1;")]
	[Arguments("Other.Task Load() => null;")]
	[Arguments("Task Loading => null;")]
	[Arguments("[Obsolete] Task Load() => null;")]
	[Arguments("static Task Main() => null;")]
	[Arguments("public override Task Given() => null;")]
	[Arguments("public Task Implemented() => null;")]
	[Arguments("void Load() { Task Local() => null; }")]
	public async Task WhenNameIsCorrectOrGiven_ShouldNotBeReported(string member)
		=> await Verify(member);

	private static async Task Verify(string member, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<MissingAsyncSuffixAnalyzer>.VerifyAsync(
			$$"""
			  using System;
			  using System.Collections.Generic;
			  using System.Threading.Tasks;

			  partial class MyClass : Base, IContract
			  {
			  	{{member}}
			  }
			  class Base { [Obsolete] public virtual Task Given() => null; }
			  interface IContract { [Obsolete] Task Implemented() => null; }
			  namespace Other { class Task { } }
			  """,
			expected: expected);
}
