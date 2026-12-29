using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Awaits a task instead of blocking on it like reported by GRD5003.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class BlockingOnAsyncCodeCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD5003");

	/// <inheritdoc />
	protected override string Title => "Await the task";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
		=> root.FindNode(diagnostic.Location.SourceSpan).Parent is MemberAccessExpressionSyntax member &&
		   CanAwait(member) &&
		   GetTask(GetBlockingExpression(member)) is not null;

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		IEnumerable<ExpressionSyntax> expressions = diagnostics.Select(diagnostic =>
			GetBlockingExpression((MemberAccessExpressionSyntax)root.FindNode(diagnostic.Location.SourceSpan).Parent!));
		return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNodes(expressions,
			(blocking, current) => Await(GetTask(current)!, blocking))));
	}

	/// <remarks>
	///     In <c>task.Result()</c>, the call belongs to the result.
	/// </remarks>
	private static ExpressionSyntax GetBlockingExpression(MemberAccessExpressionSyntax member)
		=> member is { Name.Identifier.ValueText: not "Result", Parent: InvocationExpressionSyntax call, }
			? call
			: member;

	/// <remarks>
	///     A function that is not async needs another return type, which also changes its callers.
	/// </remarks>
	private static bool CanAwait(SyntaxNode node)
		=> !node.Ancestors().Any(ancestor => ancestor is LockStatementSyntax or QueryExpressionSyntax or
			   CatchFilterClauseSyntax ||
			   // In `a?.B.Result` the task is only a part of the expression.
			   (ancestor is ConditionalAccessExpressionSyntax access && access.WhenNotNull.Span.Contains(node.Span))) &&
		   node.Ancestors()
			   .Select(ancestor => ancestor switch
			   {
				   AnonymousFunctionExpressionSyntax lambda => lambda.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword),
				   LocalFunctionStatementSyntax function => function.Modifiers.Any(SyntaxKind.AsyncKeyword),
				   MemberDeclarationSyntax member => member.Modifiers.Any(SyntaxKind.AsyncKeyword),
				   _ => (bool?)null,
			   })
			   .FirstOrDefault(isAsync => isAsync is not null) is true;

	private static ExpressionSyntax? GetTask(SyntaxNode blocking)
		=> blocking switch
		{
			MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Result", } result => result.Expression,
			InvocationExpressionSyntax
			{
				ArgumentList.Arguments.Count: 0,
				Expression: MemberAccessExpressionSyntax { Name.Identifier.ValueText: "Wait", } wait,
			} => wait.Expression,
			InvocationExpressionSyntax
			{
				Expression: MemberAccessExpressionSyntax
				{
					Name.Identifier.ValueText: "GetResult",
					Expression: InvocationExpressionSyntax
					{
						Expression: MemberAccessExpressionSyntax
						{
							Name.Identifier.ValueText: "GetAwaiter",
						} awaiter,
					},
				},
			} => awaiter.Expression,
			_ => null,
		};

	private static ExpressionSyntax Await(ExpressionSyntax task, ExpressionSyntax blocking)
	{
		ExpressionSyntax result = SyntaxFactory.AwaitExpression(
			SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.AwaitKeyword,
				SyntaxFactory.TriviaList(SyntaxFactory.Space)),
			task.WithoutTrivia());
		return (blocking.Parent is MemberAccessExpressionSyntax or ElementAccessExpressionSyntax or
				ConditionalAccessExpressionSyntax or InvocationExpressionSyntax or PostfixUnaryExpressionSyntax
			? SyntaxFactory.ParenthesizedExpression(result)
			: result).WithTriviaFrom(blocking);
	}
}
