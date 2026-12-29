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
///     Marks a keyword in an XML comment that is reported by GRD4005 with <c>langword</c>.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class KeywordInCommentCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4005");

	/// <inheritdoc />
	protected override string Title => "Use langword";

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		return document.WithText(text.WithChanges(diagnostics.Select(diagnostic => new TextChange(
			diagnostic.Location.SourceSpan,
			$"<see langword=\"{diagnostic.Properties["Keyword"]}\" />"))));
	}
}
