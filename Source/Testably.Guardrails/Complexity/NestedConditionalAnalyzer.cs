using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Complexity;

/// <summary>
///     Reports conditional expressions that are nested in another one.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NestedConditionalAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.NestedConditional);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeConditional, SyntaxKind.ConditionalExpression);
	}

	/// <remarks>
	///     Expressions inside a reported one are skipped, because resolving the outer nesting changes them as well.
	/// </remarks>
	private static void AnalyzeConditional(SyntaxNodeAnalysisContext context)
	{
		ConditionalExpressionSyntax conditional = (ConditionalExpressionSyntax)context.Node;
		if (IsNested(conditional) && !GetEnclosingConditionals(conditional).Any(IsNested))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.NestedConditional,
				conditional.GetLocation()));
		}
	}

	private static bool IsNested(ConditionalExpressionSyntax conditional)
		=> GetEnclosingConditionals(conditional).FirstOrDefault() is { } enclosing &&
		   !IsNextLineOfChain(enclosing, conditional);

	/// <summary>
	///     Whether each condition starts a line together with its value, so that the chain reads like a table.
	/// </summary>
	private static bool IsNextLineOfChain(ConditionalExpressionSyntax previous, ConditionalExpressionSyntax next)
		=> previous.WhenFalse == next &&
		   HasValueOnLineOfCondition(previous) &&
		   HasValueOnLineOfCondition(next) &&
		   GetLine(previous.WhenTrue.GetLastToken()) < GetLine(next.GetFirstToken());

	private static bool HasValueOnLineOfCondition(ConditionalExpressionSyntax conditional)
		=> GetLine(conditional.Condition.GetLastToken()) == GetLine(conditional.WhenTrue.GetFirstToken());

	private static int GetLine(SyntaxToken token)
		=> token.GetLocation().GetLineSpan().StartLinePosition.Line;

	/// <remarks>
	///     A lambda is read on its own, so it does not continue the nesting.
	/// </remarks>
	private static IEnumerable<ConditionalExpressionSyntax> GetEnclosingConditionals(SyntaxNode node)
		=> node.Ancestors()
			.TakeWhile(ancestor => ancestor is not (AnonymousFunctionExpressionSyntax or StatementSyntax))
			.OfType<ConditionalExpressionSyntax>();
}
