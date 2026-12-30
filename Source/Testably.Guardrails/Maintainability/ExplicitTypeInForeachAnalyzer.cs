using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports <see langword="foreach" /> loops that declare their variable with an explicit type.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExplicitTypeInForeachAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.ExplicitTypeInForeach);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeLoop, SyntaxKind.ForEachStatement);
	}

	private static void AnalyzeLoop(SyntaxNodeAnalysisContext context)
	{
		ForEachStatementSyntax loop = (ForEachStatementSyntax)context.Node;
		TypeSyntax type = GetTypeWithoutModifiers(loop.Type);
		if (type.IsVar ||
		    context.SemanticModel.GetForEachStatementInfo(loop).ElementType is not { } elementType ||
		    // With nullable reference types, the syntax of the type returns the element type instead.
		    context.SemanticModel.GetDeclaredSymbol(loop, context.CancellationToken)?.Type is not { } variableType)
		{
			return;
		}

		bool hasCast = !context.Compilation.ClassifyConversion(elementType, variableType).IsIdentity;
		if (hasCast ? elementType.SpecialType is SpecialType.System_Object : !HasSameName(elementType, variableType))
		{
			return;
		}

		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ExplicitTypeInForeach, type.GetLocation(),
			ImmutableDictionary<string, string?>.Empty.Add("HasCast", hasCast ? "true" : null),
			loop.Identifier.ValueText));
	}

	/// <remarks>
	///     The names differ for a tuple with other names for its elements, and for <see langword="dynamic" />
	///     instead of <see langword="object" />.
	/// </remarks>
	private static bool HasSameName(ITypeSymbol first, ITypeSymbol second)
		=> string.Equals(first.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
			second.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), StringComparison.Ordinal);

	/// <summary>
	///     The type without <see langword="scoped" />, <see langword="ref" /> and <see langword="readonly" />.
	/// </summary>
	private static TypeSyntax GetTypeWithoutModifiers(TypeSyntax type)
		=> type switch
		{
			ScopedTypeSyntax scoped => GetTypeWithoutModifiers(scoped.Type),
			RefTypeSyntax reference => reference.Type,
			_ => type,
		};
}
