using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class AssemblyTests
{
	[Test]
	public async Task References_ShouldOnlyContainAssembliesProvidedByTheCompiler()
	{
		IEnumerable<string?> unexpectedReferences = Assembly.Load("Testably.Guardrails.TestConventions")
			.GetReferencedAssemblies()
			.Select(reference => reference.Name)
			.Where(name => name is not ("netstandard" or "System.Collections.Immutable") &&
			               name?.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal) != true);

		await That(unexpectedReferences).IsEmpty()
			.Because("the package ships no dependencies, so the compiler could not load the analyzers");
	}
}
