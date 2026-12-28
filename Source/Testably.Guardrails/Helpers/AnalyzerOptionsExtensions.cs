using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

	/// <summary>
	///     Reads the values of a comma-separated list from the <c>.editorconfig</c>.
	/// </summary>
	public static IEnumerable<string> GetList(this AnalyzerOptions options, SyntaxTree tree, string key)
		=> options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(key, out string? value)
			? value.Split(',')
				.Select(item => item.Trim())
				.Where(item => item.Length > 0)
			: [];
}
