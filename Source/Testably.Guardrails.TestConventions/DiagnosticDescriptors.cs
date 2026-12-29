using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.TestConventions;

internal static class DiagnosticDescriptors
{
	private const string ConfigurationCategory = "Configuration";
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

	public static readonly DiagnosticDescriptor TestName = new(
		"GRT1002",
		"Name of a test does not match the pattern",
		"The name of the test '{0}' does not match '{1}'",
		StructureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Names with the same structure are easier to read and to find.",
		HelpLink + "grt1002");

	public static readonly DiagnosticDescriptor InvalidConfiguration = new(
		"GRT0001",
		"Invalid configuration of a rule",
		"The rule has no effect: {0}",
		ConfigurationCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A rule with an invalid configuration does not report anything.",
		HelpLink + "grt0001",
		WellKnownDiagnosticTags.CompilationEnd);
}
