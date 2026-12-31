using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Testably.Guardrails.TestConventions.CodeFixers;

internal static class MemberOrder
{
	/// <summary>
	///     Sorts the members of the types with a finding by the order in its properties.
	/// </summary>
	public static SyntaxNode Apply(SyntaxNode root, ImmutableArray<Diagnostic> diagnostics)
	{
		Dictionary<TypeDeclarationSyntax, int[]> orders = diagnostics.ToDictionary(
			diagnostic => GetType(root, diagnostic),
			diagnostic => diagnostic.Properties["Order"]!.Split(',')
				.Select(index => int.Parse(index, CultureInfo.InvariantCulture)).ToArray());
		return root.ReplaceNodes(orders.Keys,
			(type, current) => current.WithMembers(Sort(current.Members, orders[type])));
	}

	/// <summary>
	///     The type that contains the reported member.
	/// </summary>
	public static TypeDeclarationSyntax GetType(SyntaxNode root, Diagnostic diagnostic)
		=> (TypeDeclarationSyntax)root.FindNode(diagnostic.Location.SourceSpan)
			.FirstAncestorOrSelf<MemberDeclarationSyntax>()!.Parent!;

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
