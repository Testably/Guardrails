using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports expected exceptions of which only the type is checked.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExceptionWithoutDetailsAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.ExceptionWithoutDetails);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
	}

	private static void AnalyzeInvocation(OperationAnalysisContext context)
	{
		IInvocationOperation invocation = (IInvocationOperation)context.Operation;
		if (invocation.TargetMethod is
			    { Name: "Throws" or "ThrowsExactly", ContainingType.Name: "ThatDelegate", } method &&
		    method.ContainingNamespace.ToDisplayString() is "aweXpect.Delegates" &&
		    invocation.Syntax is InvocationExpressionSyntax
		    {
			    Expression: MemberAccessExpressionSyntax { Name: { } name, },
		    } syntax &&
		    IsOnlyAwaited(syntax))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ExceptionWithoutDetails,
				name.GetLocation()));
		}
	}

	/// <summary>
	///     Whether nothing checks the exception in the rest of the expectation or uses the one that it returns.
	/// </summary>
	private static bool IsOnlyAwaited(ExpressionSyntax expectation)
	{
		SyntaxNode node = expectation;
		while (node.Parent is MemberAccessExpressionSyntax or InvocationExpressionSyntax)
		{
			node = node.Parent;
			if (node is MemberAccessExpressionSyntax access && IsCheck(access.Name.Identifier.ValueText))
			{
				return false;
			}
		}

		return node.Parent is AwaitExpressionSyntax
		{
			Parent: ExpressionStatementSyntax or ArrowExpressionClauseSyntax or AnonymousFunctionExpressionSyntax,
		};
	}

	private static bool IsCheck(string method)
		=> method is "Which" or "Whose" ||
		   (method.StartsWith("With", StringComparison.Ordinal) &&
		    !method.StartsWith("Without", StringComparison.Ordinal) &&
		    method is not ("Within" or "WithCancellation" or "WithTimeout"));
}
