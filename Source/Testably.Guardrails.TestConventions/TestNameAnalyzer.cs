using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports tests with a name that does not match the configured pattern.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestNameAnalyzer : DiagnosticAnalyzer
{
	private const string PatternKey = "guardrails.test_name_pattern";
	private const string DefaultPattern = "[<Context>_]*Should<Outcome>";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.TestName, DiagnosticDescriptors.InvalidConfiguration);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			Dictionary<SyntaxTree, string> treePatterns = start.Compilation.SyntaxTrees
				.ToDictionary(tree => tree, tree => GetPattern(start.Options, tree));
			Dictionary<string, TestNamePattern?> patterns = treePatterns.Values
				.Distinct(StringComparer.Ordinal)
				.ToDictionary(pattern => pattern, TestNamePattern.TryCreate, StringComparer.Ordinal);

			start.RegisterSymbolAction(symbol => AnalyzeMethod(symbol,
				patterns[treePatterns[symbol.Symbol.Locations[0].SourceTree!]]), SymbolKind.Method);
			start.RegisterCompilationEndAction(end => AnalyzeConfiguration(end, patterns));
		});
	}

	private static string GetPattern(AnalyzerOptions options, SyntaxTree tree)
		=> options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(PatternKey, out string? pattern)
			? pattern
			: DefaultPattern;

	private static void AnalyzeMethod(SymbolAnalysisContext context, TestNamePattern? pattern)
	{
		IMethodSymbol method = (IMethodSymbol)context.Symbol;
		if (pattern?.IsMatch(method.Name) == false && !method.IsOverride && method.IsTest())
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.TestName, method.Locations[0],
				method.Name, pattern));
		}
	}

	private static void AnalyzeConfiguration(CompilationAnalysisContext context,
		Dictionary<string, TestNamePattern?> patterns)
	{
		foreach (string pattern in patterns.Where(pattern => pattern.Value is null).Select(pattern => pattern.Key))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.InvalidConfiguration, Location.None,
				$"'{pattern}' in '{PatternKey}' is no valid pattern, like '{DefaultPattern}'"));
		}
	}
}
