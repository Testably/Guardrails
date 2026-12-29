using System.Linq;
using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.Helpers;

internal static class MethodSymbolExtensions
{
	/// <summary>
	///     Whether a base method or an interface decides about the signature of the <paramref name="method" />.
	/// </summary>
	public static bool IsOverrideOrImplementation(this IMethodSymbol method)
		=> method.IsOverride || !method.ExplicitInterfaceImplementations.IsEmpty ||
		   method.ContainingType.AllInterfaces
			   .SelectMany(@interface => @interface.GetMembers(method.Name))
			   .Any(member => SymbolEqualityComparer.Default.Equals(
				   method.ContainingType.FindImplementationForInterfaceMember(member), method));
}
