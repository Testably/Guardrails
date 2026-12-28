namespace Testably.Guardrails.Architecture;

/// <summary>
///     Forbids code in the namespace <paramref name="from" /> to use the namespace <paramref name="to" />.
/// </summary>
internal sealed class DependencyRule(NamespacePattern from, NamespacePattern to, string? reason)
{
	public string? Reason { get; } = reason;

	/// <remarks>
	///     Code inside the forbidden namespace may always use it, so that a rule for a whole project can forbid one
	///     of its own namespaces.
	/// </remarks>
	public bool Restricts(string source)
		=> from.Matches(source) && !to.Matches(source);

	public bool Forbids(string target)
		=> to.Matches(target);
}
