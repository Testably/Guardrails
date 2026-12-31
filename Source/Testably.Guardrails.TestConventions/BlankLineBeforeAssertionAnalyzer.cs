using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports tests without an empty line before the first assertion.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BlankLineBeforeAssertionAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.BlankLineBeforeAssertion);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
	}

	private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
	{
		MethodDeclarationSyntax method = (MethodDeclarationSyntax)context.Node;
		if (method.Body is not { Statements.Count: > 1, } body ||
		    context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)?.IsTest() != true)
		{
			return;
		}

		StatementSyntax? assertion = body.Statements.FirstOrDefault(statement =>
			ContainsAssertion(context.SemanticModel, statement, context.CancellationToken));
		if (assertion is ExpressionStatementSyntax or LocalDeclarationStatementSyntax &&
		    assertion != body.Statements[0] &&
		    IsOnNextLine(assertion))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.BlankLineBeforeAssertion,
				assertion.GetLocation(), method.Identifier.ValueText));
		}
	}

	/// <remarks>
	///     A function only contains the code for a later assertion, like <c>void Act()</c>.
	/// </remarks>
	private static bool ContainsAssertion(SemanticModel model, StatementSyntax statement,
		CancellationToken cancellationToken)
		=> statement
			.DescendantNodesAndSelf(node => node is not (AnonymousFunctionExpressionSyntax or
				LocalFunctionStatementSyntax))
			.OfType<InvocationExpressionSyntax>()
			.Any(invocation => model.GetSymbolInfo(invocation, cancellationToken).Symbol is { } method &&
			                   (IsAssertion(method) ||
			                    (IsExpectation(method) && !IsOnlyStored(invocation, statement))));

	private static bool IsAssertion(ISymbol method)
		=> method.ContainingType.Name.EndsWith("Assert", StringComparison.Ordinal) ||
		   method is IMethodSymbol { Name: "Should", IsExtensionMethod: true, };

	private static bool IsExpectation(ISymbol method)
		=> method is { Name: "That" or "ThatAll" or "ThatAny", ContainingType.Name: "Expect", };

	/// <remarks>
	///     An expectation checks nothing until it is awaited.
	/// </remarks>
	private static bool IsOnlyStored(InvocationExpressionSyntax expectation, StatementSyntax statement)
		=> statement is LocalDeclarationStatementSyntax or
			   ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax, } &&
		   !expectation.Ancestors()
			   .TakeWhile(ancestor => ancestor != statement)
			   .Any(ancestor => ancestor is AwaitExpressionSyntax);

	/// <remarks>
	///     A directive like <c>#if</c> already separates the statements.
	/// </remarks>
	private static bool IsOnNextLine(StatementSyntax statement)
	{
		SyntaxTriviaList leadingTrivia = statement.GetLeadingTrivia();
		return statement.GetFirstToken().GetPreviousToken().TrailingTrivia.Any(SyntaxKind.EndOfLineTrivia) &&
		       !leadingTrivia.Any(trivia => trivia.IsDirective) &&
		       !leadingTrivia
			       .FirstOrDefault(trivia => !trivia.IsKind(SyntaxKind.WhitespaceTrivia))
			       .IsKind(SyntaxKind.EndOfLineTrivia);
	}
}
