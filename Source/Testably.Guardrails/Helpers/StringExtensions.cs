using Microsoft.CodeAnalysis.CSharp;

namespace Testably.Guardrails.Helpers;

internal static class StringExtensions
{
	/// <summary>
	///     The <paramref name="name" /> like it is written in code, for example <c>@class</c>.
	/// </summary>
	public static string EscapeKeyword(this string name)
		=> SyntaxFacts.GetKeywordKind(name) is SyntaxKind.None ? name : "@" + name;
}
