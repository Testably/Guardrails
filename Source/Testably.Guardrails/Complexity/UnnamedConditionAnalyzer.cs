using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Complexity;

/// <summary>
///     Reports conditions with many parts that are not assigned to a variable or returned by a member.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnnamedConditionAnalyzer : DiagnosticAnalyzer
{
	private const int DefaultMaximum = 4;
	private const string MaximumKey = "dotnet_diagnostic.GRD1005.max_condition_parts";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.UnnamedCondition);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeCondition, SyntaxKind.LogicalAndExpression,
			SyntaxKind.LogicalOrExpression);
	}

	private static void AnalyzeCondition(SyntaxNodeAnalysisContext context)
	{
		SyntaxNode parent = context.Node.Ancestors().First(ancestor => !IsPartOfCondition(ancestor));
		// The outermost operator counts the parts of the whole condition.
		if (IsLogical(parent) || HasName(parent))
		{
			return;
		}

		int parts = 1 + context.Node
			.DescendantNodesAndSelf(node => IsLogical(node) || IsPartOfCondition(node))
			.Count(IsLogical);
		int maximum = context.Options.GetLimit(context.Node.SyntaxTree, MaximumKey, DefaultMaximum);
		if (parts > maximum)
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.UnnamedCondition,
				context.Node.GetLocation(), parts, maximum));
		}
	}

	private static bool IsLogical(SyntaxNode node)
		=> node.IsKind(SyntaxKind.LogicalAndExpression) || node.IsKind(SyntaxKind.LogicalOrExpression);

	private static bool IsPartOfCondition(SyntaxNode node)
		=> node is ParenthesizedExpressionSyntax || node.IsKind(SyntaxKind.LogicalNotExpression);

	private static bool HasName(SyntaxNode parent)
		=> parent is EqualsValueClauseSyntax or AssignmentExpressionSyntax or ArrowExpressionClauseSyntax or
			ReturnStatementSyntax or ArgumentSyntax { NameColon: not null, };
}
