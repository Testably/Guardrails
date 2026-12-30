using System.Collections.Generic;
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
///     Writes a comment that is reported by GRD4009 as an XML comment.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class CommentOnMemberCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4009");

	/// <inheritdoc />
	protected override string Title => "Write as an XML comment";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
		=> diagnostic.Properties["CanBeFixed"] is not null;

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		return document.WithText(text.WithChanges(diagnostics
			.Select(diagnostic => new TextChange(diagnostic.Location.SourceSpan,
				GetXmlComment(text, diagnostic.Location.SourceSpan)))));
	}

	private static string GetXmlComment(SourceText text, TextSpan comments)
	{
		TextLine firstLine = text.Lines.GetLineFromPosition(comments.Start);
		string indentation = text.ToString(TextSpan.FromBounds(firstLine.Start, comments.Start));
		string lineBreak = text.ToString(TextSpan.FromBounds(firstLine.End, firstLine.EndIncludingLineBreak));
		IEnumerable<string> lines = text.ToString(comments)
			.Split('\n')
			.Select(line => line.Trim().TrimStart('/').Trim())
			.Select(line => line.Length == 0 ? "///" : $"///     {Escape(line)}");
		return string.Join(lineBreak + indentation, new[] { "/// <remarks>", }.Concat(lines).Append("/// </remarks>"));
	}

	private static string Escape(string text)
		=> text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
