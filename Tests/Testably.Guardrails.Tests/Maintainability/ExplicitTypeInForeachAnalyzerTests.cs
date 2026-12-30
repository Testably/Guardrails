using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class ExplicitTypeInForeachAnalyzerTests
{
	[Test]
	[Arguments("foreach ([|int|] value in new List<int>()) { }", "foreach (var value in new List<int>()) { }")]
	[Arguments("foreach ([|string?|] value in new string[0]) { }", "foreach (var value in new string[0]) { }")]
	[Arguments("foreach ([|char|] value in \"text\") { }", "foreach (var value in \"text\") { }")]
	[Arguments("foreach ([|object|] value in new ArrayList()) { }", "foreach (var value in new ArrayList()) { }")]
	[Arguments("foreach ([|List<int>|] list in new List<int>[0]) { foreach ([|int|] value in list) { } }",
		"foreach (var list in new List<int>[0]) { foreach (var value in list) { } }")]
	[Arguments("foreach (ref [|int|] value in new Span<int>()) { }", "foreach (ref var value in new Span<int>()) { }")]
	[Arguments("foreach (scoped ref readonly [|int|] value in new Span<int>()) { }",
		"foreach (scoped ref readonly var value in new Span<int>()) { }")]
	[Arguments("await foreach ([|int|] value in Numbers()) { }", "await foreach (var value in Numbers()) { }")]
	public async Task WhenTypeIsExplicit_ShouldUseVar(string statement, string expected)
		=> await CodeFixVerifier<ExplicitTypeInForeachAnalyzer, ExplicitTypeInForeachCodeFixProvider>
			.VerifyAsync(Create(statement), Create(expected));

	[Test]
	[Arguments("foreach ([|byte|] value in new int[0]) { }")]
	[Arguments("foreach ([|long|] value in new int[0]) { }")]
	[Arguments("foreach ([|ArgumentException|] value in new Exception[0]) { }")]
	[Arguments("foreach ([|object|] value in new string[0]) { }")]
	public async Task WhenElementsAreCast_ShouldNotBeFixed(string statement)
		=> await CodeFixVerifier<ExplicitTypeInForeachAnalyzer, ExplicitTypeInForeachCodeFixProvider>
			.VerifyNoFixAsync(Create(statement));

	[Test]
	[Arguments("foreach (var value in new int[0]) { }")]
	[Arguments("foreach (ref var value in new Span<int>()) { }")]
	[Arguments("foreach (string value in new ArrayList()) { }")]
	[Arguments("foreach ((int A, int B) value in new (int, int)[0]) { }")]
	[Arguments("foreach (dynamic value in new List<object>()) { }")]
	[Arguments("foreach ((int a, int b) in new (int, int)[0]) { }")]
	public async Task WhenVarIsUsedOrChangesTheType_ShouldNotBeReported(string statement)
		=> await AnalyzerVerifier<ExplicitTypeInForeachAnalyzer>.VerifyAsync(Create(statement));

	[Test]
	public async Task WhenTypeIsExplicit_ShouldReportTheVariable()
		=> await AnalyzerVerifier<ExplicitTypeInForeachAnalyzer>.VerifyAsync(
			Create("foreach ({|#0:int|} value in new int[0]) { }"),
			expected: new DiagnosticResult(DiagnosticDescriptors.ExplicitTypeInForeach)
				.WithLocation(0)
				.WithArguments("value"));

	private static string Create(string statement)
		=> $$"""
		     #nullable enable
		     using System;
		     using System.Collections;
		     using System.Collections.Generic;
		     using System.Threading.Tasks;

		     class MyClass
		     {
		     	void Sync() { {{(statement.StartsWith("await", StringComparison.Ordinal) ? "" : statement)}} }
		     	async Task Async() { {{(statement.StartsWith("await", StringComparison.Ordinal) ? statement : "")}} await Task.Yield(); }
		     	async IAsyncEnumerable<int> Numbers() { await Task.Yield(); yield return 1; }
		     }
		     """;
}
