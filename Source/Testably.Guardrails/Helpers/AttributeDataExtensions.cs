using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.Helpers;

internal static class AttributeDataExtensions
{
	/// <summary>
	///     Whether the <paramref name="attribute" /> is the generated attribute with the given
	///     <paramref name="name" />.
	/// </summary>
	public static bool IsGuardrailsAttribute(this AttributeData attribute, string name)
		=> attribute.AttributeClass is
		   {
			   ContainingNamespace:
			   {
				   Name: "Guardrails",
				   ContainingNamespace: { Name: "Testably", ContainingNamespace.IsGlobalNamespace: true, },
			   },
		   } attributeClass &&
		   string.Equals(attributeClass.Name, name, StringComparison.Ordinal);

	/// <summary>
	///     Whether the argument is set. The <paramref name="value" /> is <see langword="null" /> while it is
	///     incomplete.
	/// </summary>
	public static bool TryGetNamedArgument(this AttributeData attribute, string name, out object? value)
	{
		foreach (KeyValuePair<string, TypedConstant> argument in attribute.NamedArguments)
		{
			if (string.Equals(argument.Key, name, StringComparison.Ordinal))
			{
				value = argument.Value.Value;
				return true;
			}
		}

		value = null;
		return false;
	}
}
