using System.Linq;
using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.Helpers;

internal static class CompilationExtensions
{
	private static readonly string[] TestFrameworks =
	[
		"xunit.core", "xunit.v3.core", "nunit.framework", "TUnit.Core", "MSTest.TestFramework",
		"Microsoft.VisualStudio.TestPlatform.TestFramework",
	];

	/// <summary>
	///     Whether the project references a test framework.
	/// </summary>
	public static bool IsTestProject(this Compilation compilation)
		=> compilation.ReferencedAssemblyNames.Any(assembly => TestFrameworks.Contains(assembly.Name));
}
