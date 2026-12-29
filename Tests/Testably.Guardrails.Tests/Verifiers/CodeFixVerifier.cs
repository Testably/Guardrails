using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;

namespace Testably.Guardrails.Tests.Verifiers;

/// <summary>
///     Applies the <typeparamref name="TCodeFix" /> to the findings of the <typeparamref name="TAnalyzer" />.
/// </summary>
/// <remarks>
///     Mark the findings in the source with <c>[|</c> and <c>|]</c>, and those that remain also in the fixed source.
/// </remarks>
public static class CodeFixVerifier<TAnalyzer, TCodeFix>
	where TAnalyzer : DiagnosticAnalyzer, new()
	where TCodeFix : CodeFixProvider, new()
{
	/// <summary>
	///     Verifies that the source is changed to the <paramref name="fixedSource" />, also when all are fixed at once.
	/// </summary>
	public static async Task VerifyAsync(string source, string fixedSource,
		ReferenceAssemblies? referenceAssemblies = null)
	{
		Test test = new()
		{
			TestCode = source.ReplaceLineEndings(),
			FixedCode = fixedSource.ReplaceLineEndings(),
			ReferenceAssemblies = referenceAssemblies ?? ReferenceAssemblies.Net.Net90,
		};
		await test.RunAsync();
	}

	/// <summary>
	///     Verifies that there is no code fix for the findings in the <paramref name="source" />.
	/// </summary>
	public static async Task VerifyNoFixAsync(string source)
		=> await VerifyAsync(source, source);

	private sealed class Test : CSharpCodeFixTest<TAnalyzer, TCodeFix, DefaultVerifier>
	{
		protected override ParseOptions CreateParseOptions()
			=> ((CSharpParseOptions)base.CreateParseOptions()).WithLanguageVersion(LanguageVersion.Latest);
	}
}
