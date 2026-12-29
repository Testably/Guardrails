using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports comments in the body of a test.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentInTestAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.CommentInTest);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
	}

	/// <remarks>
	///     Only the first comment is reported, because a text can span many of them.
	/// </remarks>
	private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
	{
		MethodDeclarationSyntax method = (MethodDeclarationSyntax)context.Node;
		SyntaxNode? body = (SyntaxNode?)method.Body ?? method.ExpressionBody;
		SyntaxTrivia comment = body?.DescendantTrivia().FirstOrDefault(IsUnwantedComment) ?? default;
		if (comment != default &&
		    context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)?.IsTest() == true)
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.CommentInTest, comment.GetLocation(),
				method.Identifier.ValueText));
		}
	}

	private static bool IsUnwantedComment(SyntaxTrivia trivia)
		=> (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)) &&
		   !IsForTool(trivia.ToString()) &&
		   !IsReason(trivia.Token);

	private static bool IsForTool(string comment)
	{
		string text = comment.TrimStart('/', '*', ' ', '\t');
		return text.StartsWith("ReSharper ", StringComparison.Ordinal) ||
		       text.StartsWith("language=", StringComparison.Ordinal) ||
		       text.StartsWith("lang=", StringComparison.Ordinal);
	}

	/// <summary>
	///     Whether the comment explains a suppressed warning or an empty <see langword="catch" />, for which there is no
	///     better place.
	/// </summary>
	private static bool IsReason(SyntaxToken token)
		=> token.LeadingTrivia.Any(trivia => trivia.IsKind(SyntaxKind.PragmaWarningDirectiveTrivia)) ||
		   token.Parent is BlockSyntax { Parent: CatchClauseSyntax, Statements.Count: 0, };
}
