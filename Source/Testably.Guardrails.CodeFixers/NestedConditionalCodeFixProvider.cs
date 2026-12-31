using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Options;
using Microsoft.CodeAnalysis.Text;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Writes a chain that is reported by GRD1004 with one condition per line.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class NestedConditionalCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD1004");

	/// <inheritdoc />
	protected override string Title => "Write one condition per line";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic) => GetChain(root, diagnostic) is not null;

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		DocumentOptionSet options = await document.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
		int indentationSize = options.GetOption(FormattingOptions.IndentationSize, LanguageNames.CSharp);
		return document.WithText(text.WithChanges(diagnostics
			.SelectMany(diagnostic => WriteOneConditionPerLine(text, GetChain(root, diagnostic)!, indentationSize))));
	}

	/// <summary>
	///     The conditional expressions from the outermost one, or <see langword="null" /> when a layout cannot resolve
	///     the nesting.
	/// </summary>
	private static List<ConditionalExpressionSyntax>? GetChain(SyntaxNode root, Diagnostic diagnostic)
	{
		ConditionalExpressionSyntax conditional = (ConditionalExpressionSyntax)root
			.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
		ConditionalExpressionSyntax first = conditional;
		while (first.Parent is ConditionalExpressionSyntax previous && previous.WhenFalse == first)
		{
			first = previous;
		}

		List<ConditionalExpressionSyntax> chain = new() { first, };
		while (chain[chain.Count - 1].WhenFalse is ConditionalExpressionSyntax next)
		{
			chain.Add(next);
		}

		bool canBeResolved = first != conditional &&
		                     // A line break in an interpolated string needs C# 11.
		                     !first.Ancestors().Any(ancestor => ancestor is InterpolatedStringExpressionSyntax) &&
		                     !first.DescendantTrivia().Any(trivia => !trivia.IsKind(SyntaxKind.WhitespaceTrivia) &&
		                                                             !trivia.IsKind(SyntaxKind.EndOfLineTrivia)) &&
		                     first.DescendantNodes().OfType<ConditionalExpressionSyntax>().All(chain.Contains);
		return canBeResolved ? chain : null;
	}

	private static IEnumerable<TextChange> WriteOneConditionPerLine(SourceText text,
		List<ConditionalExpressionSyntax> chain, int indentationSize)
	{
		string line = text.Lines.GetLineFromPosition(chain[0].SpanStart).ToString();
		string indentation = line.Substring(0, line.Length - line.TrimStart().Length);
		string oneLevel = indentation.StartsWith("\t", StringComparison.Ordinal)
			? "\t"
			: new string(' ', indentationSize);
		string lineBreak = text.ToString(TextSpan.FromBounds(text.Lines[0].End, text.Lines[0].EndIncludingLineBreak));
		string separator = $"{lineBreak}{indentation}{oneLevel}: ";
		foreach (ConditionalExpressionSyntax conditional in chain)
		{
			yield return new TextChange(
				TextSpan.FromBounds(conditional.Condition.Span.End, conditional.WhenTrue.SpanStart), " ? ");
			yield return new TextChange(
				TextSpan.FromBounds(conditional.WhenTrue.Span.End, conditional.WhenFalse.SpanStart), separator);
		}
	}
}
