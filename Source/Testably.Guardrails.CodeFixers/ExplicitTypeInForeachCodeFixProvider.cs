using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Replaces the type of a variable that is reported by GRD4007 with <see langword="var" />.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class ExplicitTypeInForeachCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4007");

	/// <inheritdoc />
	protected override string Title => "Use 'var'";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic) => diagnostic.Properties["HasCast"] is null;

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		return document.WithText(text.WithChanges(diagnostics
			.Select(diagnostic => new TextChange(diagnostic.Location.SourceSpan, "var"))));
	}
}
