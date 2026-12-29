using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Text;
using Testably.Guardrails.CodeFixers;

namespace Testably.Guardrails.TestConventions.CodeFixers;

/// <summary>
///     Adds the empty line that is missing before an assertion, as reported by GRT2002.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class BlankLineBeforeAssertionCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRT2002");

	/// <inheritdoc />
	protected override string Title => "Add an empty line";

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		return document.WithText(text.WithChanges(diagnostics.Select(diagnostic =>
		{
			// Before a comment that belongs to the assertion.
			int start = root.FindNode(diagnostic.Location.SourceSpan).FullSpan.Start;
			TextLine previousLine = text.Lines.GetLineFromPosition(start - 1);
			return new TextChange(new TextSpan(start, 0),
				text.ToString(TextSpan.FromBounds(previousLine.End, previousLine.EndIncludingLineBreak)));
		})));
	}
}
