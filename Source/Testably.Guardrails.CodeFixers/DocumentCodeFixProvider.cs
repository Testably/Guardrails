using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Fixes all findings of a document in one step.
/// </summary>
/// <remarks>
///     The <see cref="WellKnownFixAllProviders.BatchFixer" /> fixes each finding on its own and merges the texts, which
///     creates invalid code for changes next to each other and loses changes that add the same using.
/// </remarks>
public abstract class DocumentCodeFixProvider : CodeFixProvider
{
	/// <summary>
	///     The text of the code fix in the editor.
	/// </summary>
	protected abstract string Title { get; }

	/// <inheritdoc />
	public sealed override FixAllProvider GetFixAllProvider()
		=> FixAllProvider.Create(async (context, document, diagnostics) =>
		{
			SyntaxNode root = await GetRoot(document, context.CancellationToken).ConfigureAwait(false);
			return await Fix(document, root,
				diagnostics.Where(diagnostic => CanFix(root, diagnostic)).ToImmutableArray(),
				context.CancellationToken).ConfigureAwait(false);
		});

	/// <inheritdoc />
	public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
	{
		SyntaxNode root = await GetRoot(context.Document, context.CancellationToken).ConfigureAwait(false);
		foreach (Diagnostic diagnostic in context.Diagnostics.Where(diagnostic => CanFix(root, diagnostic)))
		{
			context.RegisterCodeFix(CodeAction.Create(Title,
					cancellationToken => Fix(context.Document, root, ImmutableArray.Create(diagnostic),
						cancellationToken),
					Title),
				diagnostic);
		}
	}

	/// <summary>
	///     Whether there is a fix for the <paramref name="diagnostic" />.
	/// </summary>
	protected virtual bool CanFix(SyntaxNode root, Diagnostic diagnostic) => true;

	/// <summary>
	///     Fixes all <paramref name="diagnostics" /> in the <paramref name="document" />.
	/// </summary>
	protected abstract Task<Document> Fix(Document document, SyntaxNode root, ImmutableArray<Diagnostic> diagnostics,
		CancellationToken cancellationToken);

	private static async Task<SyntaxNode> GetRoot(Document document, CancellationToken cancellationToken)
		=> (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false))!;
}
