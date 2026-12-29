using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace Testably.Guardrails.TestConventions.Tests.Verifiers;

/// <summary>
///     Verifies the findings that are marked with <c>[|</c> and <c>|]</c> or passed as expected.
/// </summary>
public static class AnalyzerVerifier<TAnalyzer>
	where TAnalyzer : DiagnosticAnalyzer, new()
{
	public static async Task VerifyAsync(string source, string? editorConfig = null,
		params DiagnosticResult[] expected)
	{
		Test test = new()
		{
			TestCode = TestSource.Create(source),
			ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
		};
		if (editorConfig is not null)
		{
			test.TestState.AnalyzerConfigFiles.Add(("/.editorconfig", "root = true\n[*.cs]\n" + editorConfig));
		}

		test.ExpectedDiagnostics.AddRange(expected);
		await test.RunAsync();
	}

	private sealed class Test : CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
	{
		/// <remarks>
		///     The first one belongs to the rule itself, another one reports an invalid configuration.
		/// </remarks>
		protected override DiagnosticDescriptor GetDefaultDiagnostic(DiagnosticAnalyzer[] analyzers)
			=> analyzers[0].SupportedDiagnostics[0];
	}
}
