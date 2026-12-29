using System;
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
///     Formats a value that is reported by GRD5001 with the invariant culture.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp)]
[Shared]
public sealed class CultureDependentTextCodeFixProvider : DocumentCodeFixProvider
{
	private const string CultureInfo = "global::System.Globalization.CultureInfo";
	private const string FormattableString = "global::System.FormattableString";

	/// <inheritdoc />
	public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("GRD5001");

	/// <inheritdoc />
	protected override string Title => "Use the invariant culture";

	/// <inheritdoc />
	protected override async Task<Document> Fix(Document document, SyntaxNode root,
		ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
	{
		DocumentEditor editor = await DocumentEditor.CreateAsync(document, cancellationToken).ConfigureAwait(false);
		bool hasCreateWithCulture = await HasCreateWithCulture(document, cancellationToken).ConfigureAwait(false);
		// An interpolated string can contain other reported values, so the inner ones are changed first.
		foreach (ExpressionSyntax expression in diagnostics
			         .Select(diagnostic => GetExpressionToChange(root, diagnostic))
			         .Distinct()
			         .OrderBy(expression => expression.Span.Length))
		{
			editor.ReplaceNode(expression,
				GetReplacement(editor, expression, hasCreateWithCulture, cancellationToken));
		}

		return editor.GetChangedDocument();
	}

	private static ExpressionSyntax GetExpressionToChange(SyntaxNode root, Diagnostic diagnostic)
	{
		SyntaxNode value = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
		return value.Parent switch
		{
			InterpolationSyntax { Parent: InterpolatedStringExpressionSyntax text, } => text,
			ParenthesizedExpressionSyntax parenthesized => parenthesized,
			_ => (ExpressionSyntax)value,
		};
	}

	private static Func<SyntaxNode, SyntaxGenerator, SyntaxNode> GetReplacement(DocumentEditor editor,
		ExpressionSyntax expression, bool hasCreateWithCulture, CancellationToken cancellationToken)
	{
		if (expression is InterpolatedStringExpressionSyntax)
		{
			return hasCreateWithCulture
				? (text, _) => Parse(editor, text, $"string.Create({CultureInfo}.InvariantCulture, {text})")
				: (text, _) => Parse(editor, text, $"{FormattableString}.Invariant({text})");
		}

		string conversion = IsNullable(editor.SemanticModel, expression, cancellationToken)
			? "?.ToString"
			: ".ToString";
		return (value, _) => Parse(editor, value,
			$"{(CanBeReceiver(value) ? value : $"({value})")}{conversion}({CultureInfo}.InvariantCulture)");
	}

	/// <remarks>
	///     The change must be the same for all target frameworks, otherwise it results in a merge conflict.
	/// </remarks>
	private static async Task<bool> HasCreateWithCulture(Document document, CancellationToken cancellationToken)
	{
		foreach (DocumentId id in document.GetLinkedDocumentIds().Add(document.Id))
		{
			Compilation? compilation = await document.Project.Solution.GetProject(id.ProjectId)!
				.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
			if (!compilation!.GetSpecialType(SpecialType.System_String).GetMembers("Create").OfType<IMethodSymbol>()
				    .Any(method => method.Parameters.Length == 2 &&
				                   method.Parameters[0].Type.Name is "IFormatProvider"))
			{
				return false;
			}
		}

		return true;
	}

	private static bool IsNullable(SemanticModel model, ExpressionSyntax value, CancellationToken cancellationToken)
		=> model.GetTypeInfo(value, cancellationToken).Type?.OriginalDefinition.SpecialType is
			SpecialType.System_Nullable_T;

	private static bool CanBeReceiver(SyntaxNode value)
		=> value is LiteralExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax or
			InvocationExpressionSyntax or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax;

	/// <remarks>
	///     The new expression is parsed, because the formatter changes the lines around created tokens.
	/// </remarks>
	private static SyntaxNode Parse(DocumentEditor editor, SyntaxNode original, string newExpression)
	{
		ExpressionSyntax parsed = SyntaxFactory.ParseExpression(newExpression);
		return parsed
			.ReplaceNodes(parsed.DescendantNodes().Where(node => node.ToString() is CultureInfo or FormattableString),
				(type, _) => ImportNamespace(editor, type))
			.WithTriviaFrom(original);
	}

	private static SyntaxNode ImportNamespace(DocumentEditor editor, SyntaxNode type)
	{
		INamedTypeSymbol symbol =
			editor.SemanticModel.Compilation.GetTypeByMetadataName(type.ToString().Substring("global::".Length))!;
		return type
			.WithAdditionalAnnotations(editor.Generator.TypeExpression(symbol).GetAnnotations("SymbolId"))
			.WithAdditionalAnnotations(Simplifier.Annotation, Simplifier.AddImportsAnnotation);
	}
}
