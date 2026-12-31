using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class MagicValueAnalyzerTests
{
	[Test]
	[Arguments("bool a = value > {|#0:3|};", "3")]
	[Arguments("bool a = {|#0:-3|} == value;", "-3")]
	[Arguments("bool a = value >= ({|#0:3|});", "3")]
	[Arguments("bool a = text == {|#0:\"abc\"|};", "\"abc\"")]
	[Arguments("bool a = value is {|#0:3|};", "3")]
	[Arguments("bool a = value is > {|#0:3|};", "3")]
	[Arguments("bool a = text is {|#0:\"abc\"|};", "\"abc\"")]
	[Arguments("bool a = text is { Length: {|#0:3|} };", "3")]
	[Arguments("switch (value) { case {|#0:3|}: break; }", "3")]
	[Arguments("int a = value switch { {|#0:3|} => 0, _ => 7 };", "3")]
	[Arguments("int a = value * {|#0:3|};", "3")]
	[Arguments("double a = value / {|#0:1.5|};", "1.5")]
	[Arguments("value += {|#0:3|};", "3")]
	[Arguments("bool a = value > {|#0:1000|};", "1000")]
	[Arguments("int a = value + {|#0:10|};", "10")]
	[Arguments("bool a = value > {|#0:60|} * Factor;", "60")]
	public async Task WhenLogicContainsAValue_ShouldBeReported(string statement, string value)
		=> await Verify(statement, null, new DiagnosticResult(DiagnosticDescriptors.MagicValue)
			.WithLocation(0)
			.WithArguments(value));

	[Test]
	[Arguments("bool a = value > 1 || value == -1 || value != 0 || value % 2 == 0;")]
	[Arguments("bool a = text == \"\";")]
	[Arguments("double a = value / 1000 + value * 1e-6 + value / 100.0; a *= 10; a /= 0.001;")]
	[Arguments("bool a = value > Factor;")]
	[Arguments("int a = 60 * 60;")]
	[Arguments("const int A = 60; int b = value * A;")]
	[Arguments("value = 60;")]
	[Arguments("string a = \"abc\" + value + 5;")]
	[Arguments("text += \"abc\";")]
	[Arguments("Method(60 * 60, \"abc\");")]
	[Arguments("int a = value > 1 ? 60 : 30;")]
	public async Task WhenValueIsAllowedOrNotInLogic_ShouldNotBeReported(string statement)
		=> await Verify(statement);

	[Test]
	public async Task WhenNumbersAreConfigured_ShouldReplaceTheDefault()
		=> await Verify("bool a = value > 100 || value > 1.0 || value > {|#0:2|};",
			"dotnet_diagnostic.GRD4014.allowed_numbers = 1, 100, other",
			new DiagnosticResult(DiagnosticDescriptors.MagicValue)
				.WithLocation(0)
				.WithArguments("2"));

	[Test]
	public async Task WhenProjectContainsTests_ShouldNotBeReported()
	{
		CSharpAnalyzerTest<MagicValueAnalyzer, DefaultVerifier> test = new()
		{
			TestCode = "class MyClass { bool IsValid(int value) => value > 3; }",
			ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
		};
		test.TestState.AdditionalReferences.Add(typeof(TestAttribute).Assembly);

		await test.RunAsync();
	}

	[Test]
	[Arguments("true")]
	[Arguments("other")]
	public async Task WhenStringsAreNotTurnedOff_ShouldBeReported(string reportStrings)
		=> await Verify("bool a = text == {|#0:\"abc\"|};",
			$"dotnet_diagnostic.GRD4014.report_strings = {reportStrings}",
			new DiagnosticResult(DiagnosticDescriptors.MagicValue)
				.WithLocation(0)
				.WithArguments("\"abc\""));

	[Test]
	public async Task WhenStringsAreTurnedOff_ShouldOnlyReportNumbers()
		=> await Verify("bool a = text == \"abc\" || text is \"def\" || value > {|#0:3|};",
			"dotnet_diagnostic.GRD4014.report_strings = false",
			new DiagnosticResult(DiagnosticDescriptors.MagicValue)
				.WithLocation(0)
				.WithArguments("3"));

	private static async Task Verify(string statement, string? editorConfig = null, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<MagicValueAnalyzer>.VerifyAsync(
			$$"""
			  using System;

			  class MyClass
			  {
			  	const int Factor = 60;
			  	static readonly Func<int, bool> IsLarge = value => value > 50;
			  	void Method(int value, string text = "abc") { {{statement}} }
			  	public override int GetHashCode() => Factor.GetHashCode() * 397;
			  }
			  """, editorConfig, expected);
}
