using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Testably.Guardrails.CodeFixers;

namespace Testably.Guardrails.TestConventions.CodeFixers;

/// <summary>
///     Moves the members that are reported by GRT1005 behind the last test.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class MemberBetweenTestsCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRT1005");

	/// <inheritdoc />
	protected override string Title => "Move the other members behind the tests";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
		=> !MemberOrder.GetType(root, diagnostic).Members
			.Any(member => member.GetLeadingTrivia().Any(trivia => trivia.IsDirective));

	/// <inheritdoc />
	protected override Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken)
		=> Task.FromResult(document.WithSyntaxRoot(MemberOrder.Apply(root, diagnostics)));
}
