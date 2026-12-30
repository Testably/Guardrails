using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports async methods without the suffix <c>Async</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MissingAsyncSuffixAnalyzer : DiagnosticAnalyzer
{
	private const string Suffix = "Async";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.MissingAsyncSuffix);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
	}

	private static void AnalyzeMethod(SymbolAnalysisContext context)
	{
		IMethodSymbol method = (IMethodSymbol)context.Symbol;
		if (method is { MethodKind: MethodKind.Ordinary, PartialDefinitionPart: null, } &&
		    IsAsync(method.ReturnType) &&
		    !HasSuffix(method.Name) &&
		    CanBeRenamed(method))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.MissingAsyncSuffix,
				method.Locations[0], method.Name));
		}
	}

	private static bool IsAsync(ITypeSymbol type)
		=> type.Name switch
		{
			"Task" or "ValueTask" => type.ContainingNamespace.ToDisplayString() is "System.Threading.Tasks",
			"IAsyncEnumerable" => type.ContainingNamespace.ToDisplayString() is "System.Collections.Generic",
			_ => false,
		};

	private static bool HasSuffix(string name)
		=> name.EndsWith(Suffix, StringComparison.Ordinal) ||
		   name.Contains(Suffix + "_") ||
		   name.EndsWith("AsyncEnumerable", StringComparison.Ordinal);

	private static bool CanBeRenamed(IMethodSymbol method)
		// The attributes of both parts of a partial method count.
		=> method.GetAttributes().IsEmpty &&
		   !method.IsOverrideOrImplementation() &&
		   !IsEntryPoint(method);

	private static bool IsEntryPoint(IMethodSymbol method)
		=> method is { IsStatic: true, Name: "Main" or "<Main>$", };
}
