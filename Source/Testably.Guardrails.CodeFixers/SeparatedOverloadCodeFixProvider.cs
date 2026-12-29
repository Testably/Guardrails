using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Moves an overload that is reported by GRD4004 behind the previous one.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class SeparatedOverloadCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4004");

	/// <inheritdoc />
	protected override string Title => "Move next to the other overloads";

	/// <remarks>
	///     Moving a member across a <c>#if</c> or <c>#region</c> would change what the directive applies to.
	/// </remarks>
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
	{
		MemberDeclarationSyntax overload = GetOverload(root, diagnostic);
		return !overload.ContainsDirectives &&
		       GetMembers(overload).TakeWhile(member => member != overload).All(member => !member.ContainsDirectives);
	}

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken)
	{
		ILookup<TypeDeclarationSyntax, Diagnostic> types = diagnostics
			.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
			.ToLookup(diagnostic => (TypeDeclarationSyntax)GetOverload(root, diagnostic).Parent!);
		return Task.FromResult(document.WithSyntaxRoot(root.ReplaceNodes(types.Select(type => type.Key),
			(type, current) => current.WithMembers(new SyntaxList<MemberDeclarationSyntax>(
				GetNewOrder(root, type, types[type]).Select(index => current.Members[index]))))));
	}

	/// <summary>
	///     The previous indexes of the members in their new order.
	/// </summary>
	private static List<int> GetNewOrder(SyntaxNode root, TypeDeclarationSyntax type,
		IEnumerable<Diagnostic> diagnostics)
	{
		List<int> order = Enumerable.Range(0, type.Members.Count).ToList();
		foreach (Diagnostic diagnostic in diagnostics)
		{
			int overload = type.Members.IndexOf(GetOverload(root, diagnostic));
			int previousStart = int.Parse(diagnostic.Properties["Previous"]!, CultureInfo.InvariantCulture);
			order.Remove(overload);
			order.Insert(order.FindIndex(index => type.Members[index].SpanStart == previousStart) + 1, overload);
		}

		return order;
	}

	private static MemberDeclarationSyntax GetOverload(SyntaxNode root, Diagnostic diagnostic)
		=> (MemberDeclarationSyntax)root.FindNode(diagnostic.Location.SourceSpan);

	private static SyntaxList<MemberDeclarationSyntax> GetMembers(MemberDeclarationSyntax overload)
		=> ((TypeDeclarationSyntax)overload.Parent!).Members;
}
