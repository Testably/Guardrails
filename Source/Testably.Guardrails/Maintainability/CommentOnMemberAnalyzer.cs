using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports normal comments on types and members.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentOnMemberAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.CommentOnMember);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeMember,
			SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.InterfaceDeclaration,
			SyntaxKind.EnumDeclaration, SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration,
			SyntaxKind.DelegateDeclaration, SyntaxKind.EnumMemberDeclaration, SyntaxKind.FieldDeclaration,
			SyntaxKind.EventFieldDeclaration, SyntaxKind.EventDeclaration, SyntaxKind.PropertyDeclaration,
			SyntaxKind.IndexerDeclaration, SyntaxKind.MethodDeclaration, SyntaxKind.OperatorDeclaration,
			SyntaxKind.ConversionOperatorDeclaration, SyntaxKind.ConstructorDeclaration,
			SyntaxKind.DestructorDeclaration);
	}

	private static void AnalyzeMember(SyntaxNodeAnalysisContext context)
	{
		SyntaxTriviaList trivia = context.Node.GetLeadingTrivia();
		ImmutableArray<SyntaxTrivia> comments = trivia
			.GetLastComments()
			.TakeWhile(comment => !comment.IsDocumentation() && !IsForTool(comment.ToString()))
			.ToImmutableArray();
		if (!comments.ContainComment())
		{
			return;
		}

		bool canBeFixed = !trivia.Any(SyntaxTriviaExtensions.IsDocumentation) &&
		                  comments.All(comment => comment.IsKind(SyntaxKind.SingleLineCommentTrivia));
		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.CommentOnMember,
			Location.Create(context.Node.SyntaxTree,
				TextSpan.FromBounds(comments[comments.Length - 1].SpanStart, comments[0].Span.End)),
			ImmutableDictionary<string, string?>.Empty.Add("CanBeFixed", canBeFixed ? "true" : null)));
	}

	private static bool IsForTool(string comment)
	{
		string text = comment.TrimStart('/', '*', ' ', '\t');
		return text.StartsWith("ReSharper ", StringComparison.Ordinal) ||
		       text.StartsWith("language=", StringComparison.Ordinal) ||
		       text.StartsWith("lang=", StringComparison.Ordinal);
	}
}
