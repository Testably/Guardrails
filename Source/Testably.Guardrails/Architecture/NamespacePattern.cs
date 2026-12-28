using System;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace Testably.Guardrails.Architecture;

/// <summary>
///     A namespace, which includes all namespaces below it when it ends with <c>.*</c>. A single <c>*</c> matches every
///     namespace.
/// </summary>
internal sealed class NamespacePattern
{
	private const string Wildcard = ".*";
	public static readonly NamespacePattern Any = new("", includesChildren: true);

	private readonly bool _includesChildren;
	private readonly string _namespace;

	private NamespacePattern(string @namespace, bool includesChildren)
	{
		_namespace = @namespace;
		_includesChildren = includesChildren;
	}

	public static NamespacePattern? TryParse(string pattern)
	{
		if (pattern is "*")
		{
			return Any;
		}

		bool includesChildren = pattern.EndsWith(Wildcard, StringComparison.Ordinal);
		string @namespace = includesChildren
			? pattern.Substring(0, pattern.Length - Wildcard.Length)
			: pattern;
		return @namespace.Split('.').All(SyntaxFacts.IsValidIdentifier)
			? new NamespacePattern(@namespace, includesChildren)
			: null;
	}

	public bool Matches(string @namespace)
	{
		if (!_includesChildren)
		{
			return string.Equals(@namespace, _namespace, StringComparison.Ordinal);
		}

		return _namespace.Length == 0 ||
		       (@namespace.StartsWith(_namespace, StringComparison.Ordinal) &&
		        (@namespace.Length == _namespace.Length || @namespace[_namespace.Length] == '.'));
	}

	/// <summary>
	///     Whether this pattern matches every namespace that the <paramref name="other" /> pattern matches.
	/// </summary>
	public bool Includes(NamespacePattern other)
		=> Matches(other._namespace) && (_includesChildren || !other._includesChildren);
}
