using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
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
		=> Task.FromResult(document.WithSyntaxRoot(MemberOrder.Apply(root, diagnostics)));
}
