using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.TestConventions;

internal static class DiagnosticDescriptors
{
	private const string StructureCategory = "Structure";

	private const string HelpLink =
		"https://github.com/Testably/Guardrails/blob/main/Source/Testably.Guardrails.TestConventions/README.md#";

	public static readonly DiagnosticDescriptor TestClassName = new(
		"GRT1001",
		"Name of a test class does not end in 'Tests'",
		"The name of the test class '{0}' does not end in 'Tests'",
		StructureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"The suffix separates a test class from the type under test.",
		HelpLink + "grt1001");
}
