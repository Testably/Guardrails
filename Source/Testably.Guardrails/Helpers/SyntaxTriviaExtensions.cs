using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Testably.Guardrails.Helpers;

internal static class SyntaxTriviaExtensions
{
	/// <summary>
	///     Whether a comment in the <paramref name="trivia" /> contains text.
	/// </summary>
	public static bool ContainComment(this IEnumerable<SyntaxTrivia> trivia)
		=> trivia.Any(item => item.IsComment() && item.ToString().Any(char.IsLetter));

	/// <summary>
	///     The comments at the end of the <paramref name="trivia" /> from the last to the first, up to an empty line or
	///     a directive.
	/// </summary>
	public static IEnumerable<SyntaxTrivia> GetLastComments(this IEnumerable<SyntaxTrivia> trivia)
	{
		int lineBreaks = 0;
		foreach (SyntaxTrivia item in trivia.Reverse())
		{
			if (item.IsKind(SyntaxKind.EndOfLineTrivia) && ++lineBreaks == 2)
			{
				yield break;
			}

			if (item.IsComment())
			{
				lineBreaks = 0;
				yield return item;
			}
			else if (!item.IsKind(SyntaxKind.WhitespaceTrivia) && !item.IsKind(SyntaxKind.EndOfLineTrivia))
			{
				yield break;
			}
		}
	}

	/// <remarks>
	///     Without <c>GenerateDocumentationFile</c>, the compiler treats an XML comment like a normal one.
	/// </remarks>
	public static bool IsDocumentation(this SyntaxTrivia trivia)
		=> trivia.HasStructure
			? trivia.GetStructure() is DocumentationCommentTriviaSyntax
			: trivia.ToString() is { } text && (text.StartsWith("///", StringComparison.Ordinal) ||
			                                    text.StartsWith("/**", StringComparison.Ordinal));

	public static bool IsComment(this SyntaxTrivia trivia)
		=> trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);
}
