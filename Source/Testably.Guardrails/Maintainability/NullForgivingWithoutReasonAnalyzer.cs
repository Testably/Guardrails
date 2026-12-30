using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports null-forgiving operators without an explanation.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NullForgivingWithoutReasonAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.NullForgivingWithoutReason);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeOperator, SyntaxKind.SuppressNullableWarningExpression);
	}

	private static void AnalyzeOperator(SyntaxNodeAnalysisContext context)
	{
		SyntaxToken token = ((PostfixUnaryExpressionSyntax)context.Node).OperatorToken;
		SyntaxNode container = GetContainer(context.Node);
		if (!HasReason(container, token) &&
		    !container.DescendantNodes(TextSpan.FromBounds(container.SpanStart, token.SpanStart))
			    .OfType<PostfixUnaryExpressionSyntax>()
			    .Any(other => other.IsKind(SyntaxKind.SuppressNullableWarningExpression) &&
			                  other.OperatorToken.SpanStart < token.SpanStart &&
			                  GetContainer(other) == container))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.NullForgivingWithoutReason,
				token.GetLocation()));
		}
	}

	private static SyntaxNode GetContainer(SyntaxNode node)
		=> node.Ancestors().First(ancestor => ancestor is StatementSyntax or MemberDeclarationSyntax);

	/// <summary>
	///     The reason is a comment between the start of the statement and the end of the line with the operator, or
	///     behind the statement.
	/// </summary>
	private static bool HasReason(SyntaxNode container, SyntaxToken token)
	{
		int endOfLine = token.SyntaxTree!.GetText().Lines.GetLineFromPosition(token.SpanStart).End;
		return container
			.DescendantTrivia(TextSpan.FromBounds(container.FullSpan.Start, endOfLine))
			.Concat(container.GetTrailingTrivia())
			.Where(trivia => !trivia.IsDocumentation())
			.ContainComment();
	}
}
