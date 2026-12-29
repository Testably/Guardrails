using System.Linq;
using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.TestConventions.Helpers;

internal static class SymbolExtensions
{
	/// <summary>
	///     Whether the <paramref name="type" /> contains a test itself.
	/// </summary>
	public static bool IsTestClass(this INamedTypeSymbol type)
		=> type.TypeKind is TypeKind.Class && type.GetMembers().OfType<IMethodSymbol>().Any(IsTest);

	/// <summary>
	///     Whether the <paramref name="method" /> is a test of TUnit, xUnit, NUnit or MSTest.
	/// </summary>
	public static bool IsTest(this IMethodSymbol method)
		=> method.GetAttributes().Any(attribute => IsTestAttribute(attribute.AttributeClass));

	private static bool IsTestAttribute(INamedTypeSymbol? attribute)
	{
		for (INamedTypeSymbol? type = attribute; type is not null; type = type.BaseType)
		{
			if (type.Name switch
			    {
				    "TestAttribute" => type.ContainingNamespace.ToDisplayString() is "TUnit.Core" or "NUnit.Framework",
				    "TestCaseAttribute" or "TestCaseSourceAttribute" or "TheoryAttribute"
					    => type.ContainingNamespace.ToDisplayString() is "NUnit.Framework",
				    "FactAttribute" => type.ContainingNamespace.ToDisplayString() is "Xunit",
				    "TestMethodAttribute"
					    => type.ContainingNamespace.ToDisplayString() is "Microsoft.VisualStudio.TestTools.UnitTesting",
				    _ => false,
			    })
			{
				return true;
			}
		}

		return false;
	}
}
