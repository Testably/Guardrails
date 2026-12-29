using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Simplification;

namespace Testably.Guardrails.CodeFixers;

/// <summary>
///     Returns a task from a method or local function that is reported by GRD5002.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class AsyncVoidCodeFixProvider : DocumentCodeFixProvider
{
	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD5002");

	/// <inheritdoc />
	protected override string Title => "Return a task";

	/// <inheritdoc />
	protected override bool CanFix(SyntaxNode root, Diagnostic diagnostic)
		=> GetReturnType(root, diagnostic) is not null;

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		DocumentEditor editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);
		INamedTypeSymbol taskType =
			editor.SemanticModel.Compilation.GetTypeByMetadataName("System.Threading.Tasks.Task")!;
		SyntaxNode task = editor.Generator.TypeExpression(taskType)
			.WithAdditionalAnnotations(Simplifier.AddImportsAnnotation);
		foreach (TypeSyntax returnType in diagnostics.Select(diagnostic => GetReturnType(root, diagnostic)!))
		{
			editor.ReplaceNode(returnType, task.WithTriviaFrom(returnType));
		}

		return editor.GetChangedDocument();
	}

	/// <remarks>
	///     The parts of a partial method must have the same return type, but only one of them is reported.
	/// </remarks>
	private static TypeSyntax? GetReturnType(SyntaxNode root, Diagnostic diagnostic)
		=> root.FindNode(diagnostic.Location.SourceSpan) switch
		{
			MethodDeclarationSyntax method when !method.Modifiers.Any(SyntaxKind.PartialKeyword) => method.ReturnType,
			LocalFunctionStatementSyntax localFunction => localFunction.ReturnType,
			_ => null,
		};
}
