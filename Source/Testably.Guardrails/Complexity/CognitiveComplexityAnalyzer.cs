using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Complexity;

/// <summary>
///     Reports members whose cognitive complexity is too high.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CognitiveComplexityAnalyzer : DiagnosticAnalyzer
{
	private const int DefaultMaximum = 15;
	private const string MaximumKey = "dotnet_diagnostic.GRD1001.max_cognitive_complexity";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.CognitiveComplexity);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCodeBlockAction(AnalyzeCodeBlock);
	}

	private static void AnalyzeCodeBlock(CodeBlockAnalysisContext context)
	{
		CognitiveComplexityWalker walker = new(context.OwningSymbol, context.SemanticModel);
		walker.Visit(context.CodeBlock);

		int maximum = context.Options.GetLimit(context.CodeBlock.SyntaxTree, MaximumKey, DefaultMaximum);
		if (walker.Complexity <= maximum)
		{
			return;
		}

		if (GetAllowComplexityAttribute(context.OwningSymbol) is { } attribute)
		{
			KeyValuePair<string, TypedConstant> allowed = attribute.NamedArguments
				.FirstOrDefault(argument => argument.Key is "Max");
			if (allowed.Value.Value is not int allowedMaximum || walker.Complexity <= allowedMaximum)
			{
				return;
			}

			maximum = allowedMaximum;
		}

		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.CognitiveComplexity,
			GetLocation(context.CodeBlock, context.OwningSymbol),
			context.OwningSymbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat),
			walker.Complexity, maximum));
	}

	/// <summary>
	///     The attribute closest to the <paramref name="member" />, so that a member can override its type.
	/// </summary>
	private static AttributeData? GetAllowComplexityAttribute(ISymbol member)
	{
		for (ISymbol? symbol = member; symbol is not null and not INamespaceSymbol; symbol = GetParent(symbol))
		{
			AttributeData? attribute = symbol.GetAttributes().FirstOrDefault(data => data.AttributeClass is
			{
				Name: "AllowComplexityAttribute",
				ContainingNamespace:
				{
					Name: "Guardrails",
					ContainingNamespace: { Name: "Testably", ContainingNamespace.IsGlobalNamespace: true, },
				},
			});
			if (attribute is not null)
			{
				return attribute;
			}
		}

		return null;

		static ISymbol? GetParent(ISymbol symbol)
			=> symbol is IMethodSymbol { AssociatedSymbol: { } propertyOrEvent, }
				? propertyOrEvent
				: symbol.ContainingSymbol;
	}

	private static Location GetLocation(SyntaxNode codeBlock, ISymbol member)
	{
		if (codeBlock is CompilationUnitSyntax compilationUnit)
		{
			return compilationUnit.Members.OfType<GlobalStatementSyntax>().First().GetLocation();
		}

		ISymbol symbol = (member as IMethodSymbol)?.AssociatedSymbol ?? member;
		return symbol.Locations.FirstOrDefault(location => location.SourceTree == codeBlock.SyntaxTree)
		       ?? codeBlock.GetLocation();
	}
}
