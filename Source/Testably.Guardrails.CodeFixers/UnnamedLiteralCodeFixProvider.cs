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
///     Adds the name of the parameter to an argument that is reported by GRD4003.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class UnnamedLiteralCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4003");

	/// <inheritdoc />
	protected override string Title => "Name the argument";

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken)
	{
		Dictionary<ArgumentSyntax, string> names = diagnostics.ToDictionary(
			diagnostic => root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<ArgumentSyntax>()!,
			diagnostic => diagnostic.Properties["Name"]!);
		return Task.FromResult(document.WithSyntaxRoot(
			root.ReplaceNodes(names.Keys, (argument, _) => AddName(argument, names[argument]))));
	}

	/// <remarks>
	///     The tokens have explicit trivia, because the default one lets the formatter change the line.
	/// </remarks>
	private static ArgumentSyntax AddName(ArgumentSyntax argument, string name)
		=> argument
			.WithoutLeadingTrivia()
			.WithNameColon(SyntaxFactory.NameColon(
				SyntaxFactory.IdentifierName(
					SyntaxFactory.ParseToken(name).WithLeadingTrivia(argument.GetLeadingTrivia())),
				SyntaxFactory.Token(SyntaxTriviaList.Empty, SyntaxKind.ColonToken,
					SyntaxFactory.TriviaList(SyntaxFactory.Space))));
}
