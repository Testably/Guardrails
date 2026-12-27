using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Helpers;

internal static class AnalyzerOptionsExtensions
{
	/// <summary>
	///     Reads a limit from the <c>.editorconfig</c>. A value that is no valid limit counts as not set.
	/// </summary>
	public static int GetLimit(this AnalyzerOptions options, SyntaxTree tree, string key, int defaultValue)
		=> options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(key, out string? value) &&
		   int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int limit)
			? limit
			: defaultValue;
}
