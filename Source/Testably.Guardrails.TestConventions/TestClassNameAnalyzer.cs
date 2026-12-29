using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports test classes with a name that does not end in <c>Tests</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestClassNameAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.TestClassName);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSymbolAction(AnalyzeType, SymbolKind.NamedType);
	}

	private static void AnalyzeType(SymbolAnalysisContext context)
	{
		INamedTypeSymbol type = (INamedTypeSymbol)context.Symbol;
		if (!type.Name.EndsWith("Tests", StringComparison.Ordinal) && type.IsTestClass())
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.TestClassName, type.Locations[0],
				type.Name));
		}
	}
}
