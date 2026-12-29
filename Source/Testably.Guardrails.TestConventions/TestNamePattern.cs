using System;
using System.Text;
using System.Text.RegularExpressions;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     A readable pattern for the names of tests, like <c>[When&lt;Condition&gt;_]Should&lt;Outcome&gt;</c>.
/// </summary>
internal sealed class TestNamePattern
{
	/// <remarks>
	///     The group is atomic, so that a long name cannot lead to an exponential number of attempts.
	/// </remarks>
	private const string Placeholder = @"(?>[\p{Lu}\p{Nd}][\p{L}\p{Nd}]*)";

	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

	private static readonly Regex Token = new(
		@"\G(?:(?<placeholder><\w+>)|(?<words>[\p{L}\p{Nd}]+(?:\|[\p{L}\p{Nd}]+)*)|(?<open>\[)|(?<close>\])(?<repeat>\*)?|_)",
		RegexOptions.ExplicitCapture, Timeout);

	private readonly Regex _regex;
	private readonly string _pattern;

	private TestNamePattern(string pattern, string regex)
	{
		_pattern = pattern;
		_regex = new Regex($"^{regex}$", RegexOptions.ExplicitCapture, Timeout);
	}

	/// <summary>
	///     Creates a pattern, or returns <see langword="null" /> when the <paramref name="pattern" /> is invalid.
	/// </summary>
	public static TestNamePattern? TryCreate(string pattern)
	{
		StringBuilder regex = new();
		int openGroups = 0;
		int position = 0;
		while (position < pattern.Length)
		{
			Match token = Token.Match(pattern, position);
			if (!token.Success || (token.Groups["close"].Success && --openGroups < 0))
			{
				return null;
			}

			if (token.Groups["open"].Success)
			{
				openGroups++;
			}

			regex.Append(Translate(token));
			position += token.Length;
		}

		return position > 0 && openGroups == 0 ? new TestNamePattern(pattern, regex.ToString()) : null;
	}

	public bool IsMatch(string name) => _regex.IsMatch(name);

	/// <inheritdoc />
	public override string ToString() => _pattern;

	private static string Translate(Match token)
	{
		if (token.Groups["placeholder"].Success)
		{
			return Placeholder;
		}

		if (token.Groups["open"].Success)
		{
			return "(";
		}

		if (token.Groups["close"].Success)
		{
			return token.Groups["repeat"].Success ? ")*" : ")?";
		}

		return $"({token.Value})";
	}
}
