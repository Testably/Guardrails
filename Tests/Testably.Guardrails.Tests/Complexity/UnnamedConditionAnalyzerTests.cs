using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Complexity;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Complexity;

public sealed class UnnamedConditionAnalyzerTests
{
	[Test]
	[Arguments("if ({|#0:a && b && c && a && b|}) { }")]
	[Arguments("if ({|#0:a || b && c || a && b|}) { }")]
	[Arguments("if ({|#0:a && !(b || (c && !(a || b)))|}) { }")]
	[Arguments("if (!({|#0:a && b && c && a && b|})) { }")]
	[Arguments("while ({|#0:a && b && c && a && b|}) { }")]
	[Arguments("_ = {|#0:a && b && c && a && b|} ? 1 : 2;")]
	[Arguments("Func<bool> isValid = () => {|#0:a && b && c && a && b|};")]
	[Arguments("Use({|#0:a && b && c && a && b|});")]
	public async Task WhenConditionIsTooLong_ShouldBeReported(string statement)
		=> await Verify(statement, null, new DiagnosticResult(DiagnosticDescriptors.UnnamedCondition)
			.WithLocation(0)
			.WithArguments(5, 4));

	[Test]
	[Arguments("if (a && b && c && a) { }")]
	[Arguments("if (a && b && c && Use(a && b && c)) { }")]
	[Arguments("bool isValid = a && b && c && a && b;")]
	[Arguments("bool isValid; isValid = !(a && b && c && a && b);")]
	[Arguments("bool IsValid() => a && b && c && a && b;")]
	[Arguments("bool IsValid() { return a && b && c && a && b; }")]
	[Arguments("Use(isValid: a && b && c && a && b);")]
	[Arguments("if (a & b & c & a & b) { }")]
	public async Task WhenConditionIsShortOrHasAName_ShouldNotBeReported(string statement)
		=> await Verify(statement);

	[Test]
	public async Task WhenMaximumIsConfigured_ShouldUseIt()
		=> await Verify("if ({|#0:a && b && c|}) { }", "dotnet_diagnostic.GRD1005.max_condition_parts = 2",
			new DiagnosticResult(DiagnosticDescriptors.UnnamedCondition)
				.WithLocation(0)
				.WithArguments(3, 2));

	private static async Task Verify(string statement, string? editorConfig = null, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<UnnamedConditionAnalyzer>.VerifyAsync(
			$$"""
			  using System;

			  class MyClass
			  {
			  	void MyMethod(bool a, bool b, bool c) { {{statement}} }
			  	static bool Use(bool isValid) => isValid;
			  }
			  """, editorConfig, expected);
}
