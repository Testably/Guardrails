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
		if (GetEnclosingConditional(context.Node) is { } enclosing && GetEnclosingConditional(enclosing) is null)
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.NestedConditional,
				context.Node.GetLocation()));
		}
	}

	/// <remarks>
	///     A lambda is read on its own, so it does not continue the nesting.
	/// </remarks>
	private static ConditionalExpressionSyntax? GetEnclosingConditional(SyntaxNode node)
		=> node.Ancestors()
			.TakeWhile(ancestor => ancestor is not (AnonymousFunctionExpressionSyntax or StatementSyntax))
			.OfType<ConditionalExpressionSyntax>()
			.FirstOrDefault();
}
