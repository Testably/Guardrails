using System;
using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.Helpers;

internal static class AttributeDataExtensions
{
	/// <summary>
	///     Whether the <paramref name="attribute" /> is the generated attribute with the given <paramref name="name" />.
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
}
