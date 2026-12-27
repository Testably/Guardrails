using System;

namespace Testably.Guardrails.Architecture;

/// <summary>
///     A namespace, which includes all namespaces below it when it ends with <c>.*</c>. A single <c>*</c> matches every
///     namespace.
/// </summary>
internal readonly struct NamespacePattern(string pattern)
{
	private const string Wildcard = ".*";

	public bool Matches(string @namespace)
	{
		if (pattern is "*")
		{
			return true;
		}

		if (!pattern.EndsWith(Wildcard, StringComparison.Ordinal))
		{
			return string.Equals(@namespace, pattern, StringComparison.Ordinal);
		}

		int length = pattern.Length - Wildcard.Length;
		return @namespace.StartsWith(pattern.Substring(0, length), StringComparison.Ordinal) &&
		       (@namespace.Length == length || @namespace[length] == '.');
	}
}
