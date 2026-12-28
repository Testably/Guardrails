using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports suppressed warnings without an explanation.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressionWithoutReasonAnalyzer : DiagnosticAnalyzer
{
	/// <summary>
	///     The placeholder of Visual Studio.
	/// </summary>
	private const string PendingJustification = "<Pending>";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.SuppressionWithoutReason);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxTreeAction(AnalyzeDirectives);
		context.RegisterSyntaxNodeAction(AnalyzeAttribute, SyntaxKind.Attribute);
	}

	private static void AnalyzeDirectives(SyntaxTreeAnalysisContext context)
	{
		SyntaxNode root = context.Tree.GetRoot(context.CancellationToken);
		if (!root.ContainsDirectives)
		{
			return;
		}

		foreach (PragmaWarningDirectiveTriviaSyntax directive in root
			         .DescendantNodes(node => node.ContainsDirectives, descendIntoTrivia: true)
			         .OfType<PragmaWarningDirectiveTriviaSyntax>())
		{
			if (directive.IsActive && directive.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword) &&
			    !HasReason(directive))
			{
				// Without the end of the line, which can contain an empty comment.
				Location location = Location.Create(context.Tree,
					TextSpan.FromBounds(directive.SpanStart, directive.EndOfDirectiveToken.GetPreviousToken(
						includeDirectives: true).Span.End));
				context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.SuppressionWithoutReason, location,
					directive.ErrorCodes.Count == 0 ? "all warnings" : directive.ErrorCodes.ToString()));
			}
		}
	}

	/// <summary>
	///     The reason is a comment behind the directive or in the lines directly above.
	/// </summary>
	private static bool HasReason(PragmaWarningDirectiveTriviaSyntax directive)
		=> directive.DescendantTrivia().ContainComment() ||
		   GetCommentsAbove(directive.ParentTrivia).ContainComment();

	private static IEnumerable<SyntaxTrivia> GetCommentsAbove(SyntaxTrivia directive)
	{
		int lineBreaks = 0;
		foreach (SyntaxTrivia trivia in directive.Token.LeadingTrivia
			         .TakeWhile(trivia => trivia != directive)
			         .Reverse())
		{
			if (trivia.IsKind(SyntaxKind.EndOfLineTrivia) && ++lineBreaks == 2)
			{
				yield break;
			}

			if (trivia.IsComment())
			{
				lineBreaks = 0;
				yield return trivia;
			}
			else if (!trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))
			{
				yield break;
			}
		}
	}

	private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context)
	{
		AttributeSyntax attribute = (AttributeSyntax)context.Node;
		if (context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol?.ContainingType
			    .ToDisplayString() is not
			    ("System.Diagnostics.CodeAnalysis.SuppressMessageAttribute" or
			    "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute"))
		{
			return;
		}

		SeparatedSyntaxList<AttributeArgumentSyntax> arguments = attribute.ArgumentList!.Arguments;
		if (arguments.FirstOrDefault(argument => argument.NameEquals?.Name.Identifier.ValueText is "Justification") is
			    { } justification && IsReason(GetText(context, justification)))
		{
			return;
		}

		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.SuppressionWithoutReason,
			attribute.GetLocation(),
			GetText(context, arguments.First(argument => argument.NameColon?.Name.Identifier.ValueText is "checkId" ||
			                                             argument == arguments[1]))));
	}

	private static string? GetText(SyntaxNodeAnalysisContext context, AttributeArgumentSyntax argument)
		=> context.SemanticModel.GetConstantValue(argument.Expression, context.CancellationToken).Value as string;

	private static bool IsReason(string? justification)
		=> !string.IsNullOrWhiteSpace(justification) &&
		   !string.Equals(justification, PendingJustification, StringComparison.Ordinal);
}
