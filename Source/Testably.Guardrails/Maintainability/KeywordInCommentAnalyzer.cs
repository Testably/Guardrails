using System.Collections.Immutable;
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
		if (context.Node is XmlElementSyntax
		    {
			    StartTag: { Name: { Prefix: null, LocalName.ValueText: "c", }, Attributes.Count: 0, },
			    Content: { Count: 1, } content,
		    } element &&
		    content[0] is XmlTextSyntax { TextTokens: { Count: 1, } tokens, } &&
		    IsKeyword(tokens[0].ValueText))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.KeywordInComment,
				element.GetLocation(),
				ImmutableDictionary<string, string?>.Empty.Add("Keyword", tokens[0].ValueText),
				tokens[0].ValueText));
		}
	}

	/// <remarks>
	///     Most contextual keywords like <c>value</c> or <c>record</c> are also common names.
	/// </remarks>
	private static bool IsKeyword(string text)
		=> text is "async" or "await" || SyntaxFacts.IsReservedKeyword(SyntaxFacts.GetKeywordKind(text));
}
