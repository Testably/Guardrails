using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Generators;
using Testably.Guardrails.Maintainability;

namespace Testably.Guardrails.Tests.Verifiers;

/// <summary>
///     Runs the <typeparamref name="TAnalyzer" /> together with the generator, like in a consuming project.
/// </summary>
public static class AnalyzerVerifier<TAnalyzer>
	where TAnalyzer : DiagnosticAnalyzer, new()
{
	/// <remarks>
	///     The check adds a <c>#pragma warning disable</c> without a reason, which is reported itself.
	/// </remarks>
	private static TestBehaviors SkippedSuppressionCheck
		=> typeof(TAnalyzer) == typeof(SuppressionWithoutReasonAnalyzer)
			? TestBehaviors.SkipSuppressionCheck
			: TestBehaviors.None;

	public static async Task VerifyAsync(string source, string? editorConfig = null,
		params DiagnosticResult[] expected)
		=> await VerifyAsync([("Test.cs", source),], editorConfig, expected);

	public static async Task VerifyAsync((string FileName, string Content)[] sources, string? editorConfig = null,
		params DiagnosticResult[] expected)
		=> await RunAsync(sources, editorConfig, OutputKind.DynamicallyLinkedLibrary, expected);

	public static async Task VerifyTopLevelStatementsAsync(string source, string? editorConfig = null,
		params DiagnosticResult[] expected)
		=> await RunAsync([("Test.cs", source),], editorConfig, OutputKind.ConsoleApplication, expected);

	private static async Task RunAsync((string FileName, string Content)[] sources, string? editorConfig,
		OutputKind outputKind, DiagnosticResult[] expected)
	{
		Test test = new()
		{
			ReferenceAssemblies = ReferenceAssemblies.Net.Net90,
			TestBehaviors = TestBehaviors.SkipGeneratedSourcesCheck | SkippedSuppressionCheck,
			TestState = { OutputKind = outputKind, },
		};
		foreach ((string fileName, string content) in sources)
		{
			test.TestState.Sources.Add(("/" + fileName, content));
		}

		if (editorConfig is not null)
		{
			test.TestState.AnalyzerConfigFiles.Add(("/.editorconfig", "root = true\n[*.cs]\n" + editorConfig));
		}

		test.ExpectedDiagnostics.AddRange(expected);
		await test.RunAsync();
	}

	private sealed class Test : CSharpAnalyzerTest<TAnalyzer, DefaultVerifier>
	{
		protected override IEnumerable<Type> GetSourceGenerators() => [typeof(AttributesGenerator),];

		protected override ParseOptions CreateParseOptions()
			=> ((CSharpParseOptions)base.CreateParseOptions()).WithLanguageVersion(LanguageVersion.Latest);
	}
}
