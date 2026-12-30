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
using Microsoft.CodeAnalysis.Text;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Writes each declaration that is reported by GRD4008 into its own statement.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class SeveralDeclarationsCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD4008");

	/// <inheritdoc />
	protected override string Title => "Write one declaration per statement";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
	{
		VariableDeclarationSyntax declaration = GetDeclaration(root, diagnostic);
		return declaration.Parent is not MemberDeclarationSyntax { AttributeLists.Count: > 0, } &&
		       declaration.DescendantTrivia().All(trivia => trivia.IsKind(SyntaxKind.WhitespaceTrivia) ||
		                                                    trivia.IsKind(SyntaxKind.EndOfLineTrivia) ||
		                                                    !declaration.Span.Contains(trivia.Span));
	}

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		return document.WithText(text.WithChanges(diagnostics
			.SelectMany(diagnostic => Separate(text, GetDeclaration(root, diagnostic)))));
	}

	private static VariableDeclarationSyntax GetDeclaration(SyntaxNode root, Diagnostic diagnostic)
		=> root.FindNode(diagnostic.Location.SourceSpan).FirstAncestorOrSelf<VariableDeclarationSyntax>()!;

	/// <summary>
	///     Replaces each comma with the end of the statement and the modifiers and type of the next one.
	/// </summary>
	private static IEnumerable<TextChange> Separate(SourceText text, VariableDeclarationSyntax declaration)
	{
		SeparatedSyntaxList<VariableDeclaratorSyntax> variables = declaration.Variables;
		TextLine line = text.Lines.GetLineFromPosition(declaration.Parent!.SpanStart);
		string content = line.ToString();
		string indentation = content.Substring(0, content.Length - content.TrimStart().Length);
		string lineBreak = text.ToString(TextSpan.FromBounds(text.Lines[0].End, text.Lines[0].EndIncludingLineBreak));
		string start = text.ToString(TextSpan.FromBounds(declaration.Parent.SpanStart, variables[0].SpanStart));
		return variables.Skip(1).Select((variable, index) => new TextChange(
			TextSpan.FromBounds(variables[index].Span.End, variable.SpanStart),
			$";{lineBreak}{indentation}{start}"));
	}
}
