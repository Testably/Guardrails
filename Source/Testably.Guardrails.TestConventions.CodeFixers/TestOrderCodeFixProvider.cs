using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Testably.Guardrails.CodeFixers;

namespace Testably.Guardrails.TestConventions.CodeFixers;

/// <summary>
///     Sorts the tests of a class that is reported by GRT1003.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class TestOrderCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRT1003");

	/// <inheritdoc />
	protected override string Title => "Sort the tests";

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken)
	{
		Dictionary<TypeDeclarationSyntax, int[]> orders = diagnostics.ToDictionary(
			diagnostic => (TypeDeclarationSyntax)root.FindNode(diagnostic.Location.SourceSpan).Parent!,
			diagnostic => diagnostic.Properties["Order"]!.Split(',')
				.Select(index => int.Parse(index, CultureInfo.InvariantCulture)).ToArray());
		return Task.FromResult(document.WithSyntaxRoot(
			root.ReplaceNodes(orders.Keys, (type, current) => current.WithMembers(Sort(current.Members, orders[type])))));
	}

	private static SyntaxList<MemberDeclarationSyntax> Sort(SyntaxList<MemberDeclarationSyntax> members, int[] order)
		=> new(order.Select((oldIndex, newIndex) => oldIndex == newIndex
			? members[newIndex]
			: members[oldIndex].WithLeadingTrivia(
				GetSeparator(members[newIndex]).Concat(
					members[oldIndex].GetLeadingTrivia().Skip(GetSeparator(members[oldIndex]).Count())))));

	/// <summary>
	///     The directives and empty lines before a member, which stay in their place.
	/// </summary>
	private static IEnumerable<SyntaxTrivia> GetSeparator(MemberDeclarationSyntax member)
	{
		SyntaxTriviaList trivia = member.GetLeadingTrivia();
		int length = 0;
		for (int index = 0; index < trivia.Count; index++)
		{
			if (trivia[index].IsDirective || (trivia[index].IsKind(SyntaxKind.EndOfLineTrivia) &&
			                                  trivia.Skip(length).Take(index - length)
				                                  .All(item => item.IsKind(SyntaxKind.WhitespaceTrivia))))
			{
				length = index + 1;
			}
		}

		return trivia.Take(length);
	}
}
