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

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Sorts the members of a type that is reported by GRD4013.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class MemberOrderCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4013");

	/// <inheritdoc />
	protected override string Title => "Sort the members";

	/// <remarks>
	///     Moving a member across a <c>#if</c> or <c>#region</c> would change what the directive applies to. Static
	///     initializers run in the order of the members, so a field must not move above a property that it can use.
	/// </remarks>
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
	{
		TypeDeclarationSyntax type = GetType(root, diagnostic);
		return !type.ContainsDirectives &&
		       !type.Members
			       .SkipWhile(member => !IsStatic(member) ||
			                            member is not PropertyDeclarationSyntax { Initializer: not null, })
			       .Any(member => IsStatic(member) && member is FieldDeclarationSyntax);
	}

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken)
	{
		Dictionary<TypeDeclarationSyntax, int[]> orders = diagnostics.ToDictionary(
			diagnostic => GetType(root, diagnostic),
			diagnostic => diagnostic.Properties["Order"]!.Split(',')
				.Select(index => int.Parse(index, CultureInfo.InvariantCulture)).ToArray());
		return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNodes(orders.Keys,
			(type, current) => current.WithMembers(Sort(current.Members, orders[type])))));
	}

	private static TypeDeclarationSyntax GetType(SyntaxNode root, Diagnostic diagnostic)
		=> (TypeDeclarationSyntax)root.FindNode(diagnostic.Location.SourceSpan)
			.FirstAncestorOrSelf<MemberDeclarationSyntax>()!.Parent!;

	private static bool IsStatic(MemberDeclarationSyntax member)
		=> member.Modifiers.Any(SyntaxKind.StaticKeyword);

	private static SyntaxList<MemberDeclarationSyntax> Sort(SyntaxList<MemberDeclarationSyntax> members, int[] order)
	{
		List<MemberDeclarationSyntax> sorted = order.Select(index => members[index]).ToList();
		return new SyntaxList<MemberDeclarationSyntax>(sorted.Select((member, index) => index == 0
			? WithEmptyLines(member, GetEmptyLines(members[0]))
			: WithEmptyLines(member, GetEmptyLinesBehind(sorted[index - 1], member))));
	}

	/// <remarks>
	///     Only fields are often directly below each other.
	/// </remarks>
	private static List<SyntaxTrivia> GetEmptyLinesBehind(MemberDeclarationSyntax previous,
		MemberDeclarationSyntax member)
	{
		List<SyntaxTrivia> emptyLines = GetEmptyLines(member);
		return emptyLines.Count == 0 && (previous is not FieldDeclarationSyntax || member is not FieldDeclarationSyntax)
			? [previous.GetTrailingTrivia().LastOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)),]
			: emptyLines;
	}

	private static MemberDeclarationSyntax WithEmptyLines(MemberDeclarationSyntax member,
		List<SyntaxTrivia> emptyLines)
		=> member.WithLeadingTrivia(emptyLines.Concat(member.GetLeadingTrivia().Skip(GetEmptyLines(member).Count)));

	private static List<SyntaxTrivia> GetEmptyLines(MemberDeclarationSyntax member)
	{
		SyntaxTriviaList trivia = member.GetLeadingTrivia();
		int length = trivia
			.TakeWhile(item => item.IsKind(SyntaxKind.WhitespaceTrivia) || item.IsKind(SyntaxKind.EndOfLineTrivia))
			.ToList()
			.FindLastIndex(item => item.IsKind(SyntaxKind.EndOfLineTrivia)) + 1;
		return trivia.Take(length).ToList();
	}
}
