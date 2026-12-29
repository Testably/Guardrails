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
///     Passes the available cancellation token to a call that is reported by GRD5004.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class CancellationTokenCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD5004");

	/// <inheritdoc />
	protected override string Title => "Pass the cancellation token";

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken)
	{
		Dictionary<ArgumentListSyntax, string> arguments = diagnostics.ToDictionary(
			diagnostic => root.FindNode(diagnostic.Location.SourceSpan)
				.FirstAncestorOrSelf<InvocationExpressionSyntax>()!.ArgumentList,
			diagnostic => diagnostic.Properties["Argument"]!);
		return Task.FromResult(document.WithSyntaxRoot(
			root.ReplaceNodes(arguments.Keys, (list, current) => AddArgument(current, arguments[list]))));
	}

	/// <remarks>
	///     The comma has explicit trivia, because the default one lets the formatter change the line.
	/// </remarks>
	private static ArgumentListSyntax AddArgument(ArgumentListSyntax list, string argument)
	{
		SyntaxNodeOrTokenList items = list.Arguments.GetWithSeparators();
		if (items.Count > 0)
		{
			items = items.Add(SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.CommaToken,
				SyntaxFactory.TriviaList(SyntaxFactory.Space)));
		}

		return list.WithArguments(SyntaxFactory.SeparatedList<ArgumentSyntax>(
			items.Add(SyntaxFactory.ParseArgumentList($"({argument})").Arguments[0])));
	}
}
