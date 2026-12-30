using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports keywords that an XML comment marks as code instead of as a keyword.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class KeywordInCommentAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.KeywordInComment);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeElement, SyntaxKind.XmlElement);
	}

	private static void AnalyzeElement(SyntaxNodeAnalysisContext context)
	{
		if (GetCode(context.Node) is { } code && IsKeyword(code) && !IsListedWithOtherValue(context.Node))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.KeywordInComment,
				context.Node.GetLocation(),
				ImmutableDictionary<string, string?>.Empty.Add("Keyword", code),
				code));
		}
	}

	private static string? GetCode(SyntaxNode? node)
		=> node is XmlElementSyntax
		   {
			   StartTag: { Name: { Prefix: null, LocalName.ValueText: "c", }, Attributes.Count: 0, },
			   Content: { Count: 1, } content,
		   } &&
		   content[0] is XmlTextSyntax { TextTokens: { Count: 1, } tokens, }
			? tokens[0].ValueText
			: null;

	/// <remarks>
	///     In a list like <c>none</c>, <c>new</c> or <c>all</c>, the text is a value and not the keyword.
	/// </remarks>
	private static bool IsListedWithOtherValue(SyntaxNode element)
	{
		List<SyntaxNode> siblings = element.Parent!.ChildNodes().ToList();
		int index = siblings.IndexOf(element);
		return IsListedWithOtherValue(siblings, index, step: 1) || IsListedWithOtherValue(siblings, index, step: -1);
	}

	private static bool IsListedWithOtherValue(List<SyntaxNode> siblings, int index, int step)
	{
		while (IsListSeparator(siblings.ElementAtOrDefault(index + step)) &&
		       GetCode(siblings.ElementAtOrDefault(index + (2 * step))) is { } code)
		{
			if (!IsKeyword(code) && code.All(character => char.IsLetterOrDigit(character) || character is '_' or '-'))
			{
				return true;
			}

			index += 2 * step;
		}

		return false;
	}

	private static bool IsListSeparator(SyntaxNode? node)
		=> node is XmlTextSyntax text &&
		   string.Concat(text.TextTokens.SelectMany(token => token.ValueText)
				   .Where(character => !char.IsWhiteSpace(character)))
			   is "," or "or" or "and" or ",or" or ",and" or "/";

	/// <remarks>
	///     Most contextual keywords like <c>value</c> or <c>record</c> are also common names.
	/// </remarks>
	private static bool IsKeyword(string text)
		=> text is "async" or "await" || SyntaxFacts.IsReservedKeyword(SyntaxFacts.GetKeywordKind(text));
}
