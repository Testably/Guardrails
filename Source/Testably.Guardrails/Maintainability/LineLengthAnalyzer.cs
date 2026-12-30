using System;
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
///     Reports lines that are too long.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LineLengthAnalyzer : DiagnosticAnalyzer
{
	private const int DefaultMaximum = 120;
	private const int DefaultTabWidth = 4;
	private const string MaximumKey = "dotnet_diagnostic.GRD4012.max_line_length";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.LineTooLong);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxTreeAction(AnalyzeLines);
	}

	private static void AnalyzeLines(SyntaxTreeAnalysisContext context)
	{
		int maximum = context.Options.GetLimit(context.Tree, MaximumKey, DefaultMaximum);
		int tabWidth = context.Options.GetLimit(context.Tree, "tab_width", DefaultTabWidth);
		SourceText text = context.Tree.GetText(context.CancellationToken);
		foreach (TextLine line in text.Lines)
		{
			int indentation = GetIndentation(text, line);
			int tabs = text.ToString(new TextSpan(line.Start, indentation)).Count(character => character is '\t');
			int additionalWidth = tabs * (tabWidth - 1);
			int length = line.Span.Length + additionalWidth;
			if (length <= maximum)
			{
				continue;
			}

			// An indentation that is wider than the maximum leaves no column to start from.
			int limit = line.Start + Math.Max(maximum - additionalWidth, indentation);
			if (CanBeWrapped(text, line, indentation, limit) &&
			    !IsFixed(context.Tree.GetRoot(context.CancellationToken), line.Start, line.Start + indentation))
			{
				context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.LineTooLong,
					Location.Create(context.Tree, TextSpan.FromBounds(limit, line.End)), length, maximum));
			}
		}
	}

	private static int GetIndentation(SourceText text, TextLine line)
	{
		int position = line.Start;
		while (position < line.End && char.IsWhiteSpace(text[position]))
		{
			position++;
		}

		return position - line.Start;
	}

	/// <remarks>
	///     A long word like a URL is also too long on a line of its own.
	/// </remarks>
	private static bool CanBeWrapped(SourceText text, TextLine line, int indentation, int limit)
	{
		int start = limit;
		while (start > line.Start + indentation && !char.IsWhiteSpace(text[start - 1]))
		{
			start--;
		}

		int end = limit;
		while (end < line.End && !char.IsWhiteSpace(text[end]))
		{
			end++;
		}

		return end - start <= limit - line.Start - indentation;
	}

	/// <summary>
	///     Whether a line break would change the code, because the line is a directive or part of a longer string.
	/// </summary>
	private static bool IsFixed(SyntaxNode root, int lineStart, int textStart)
	{
		if (root.FindTrivia(textStart).IsDirective)
		{
			return true;
		}

		SyntaxToken token = root.FindToken(lineStart);
		return (token.SpanStart < lineStart && token.Span.End > lineStart) ||
		       token.Parent!.AncestorsAndSelf().OfType<InterpolatedStringExpressionSyntax>()
			       .Any(@string => @string.SpanStart < lineStart);
	}
}
