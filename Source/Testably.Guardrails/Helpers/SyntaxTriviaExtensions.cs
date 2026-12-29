using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Testably.Guardrails.Helpers;

internal static class SyntaxTriviaExtensions
{
	/// <summary>
	///     Whether a comment in the <paramref name="trivia" /> contains text.
	/// </summary>
	public static bool ContainComment(this IEnumerable<SyntaxTrivia> trivia)
		=> trivia.Any(item => item.IsComment() && item.ToString().Any(char.IsLetter));

	public static bool IsComment(this SyntaxTrivia trivia)
		=> trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia);
}
