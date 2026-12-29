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
using Testably.Guardrails.CodeFixers;

namespace Testably.Guardrails.TestConventions.CodeFixers;

/// <summary>
///     Seals a test class that is reported by GRT1004.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class UnsealedTestClassCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRT1004");

	/// <inheritdoc />
	protected override string Title => "Seal the class";

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
		return document.WithText(text.WithChanges(diagnostics
			.Select(diagnostic => (TypeDeclarationSyntax)root.FindNode(diagnostic.Location.SourceSpan))
			.Select(type => new TextChange(new TextSpan(GetPosition(type), 0), "sealed "))));
	}

	/// <remarks>
	///     The <see langword="partial" /> modifier must be the last one.
	/// </remarks>
	private static int GetPosition(TypeDeclarationSyntax type)
		=> type.Modifiers
			.Where(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
			.DefaultIfEmpty(type.Keyword)
			.First().SpanStart;
}
