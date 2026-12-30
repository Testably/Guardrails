using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.TestConventions;

internal static class DiagnosticDescriptors
{
	private const string ConfigurationCategory = "Configuration";
	private const string ReadabilityCategory = "Readability";
	private const string ReliabilityCategory = "Reliability";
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

	public static readonly DiagnosticDescriptor TestOrder = new(
		"GRT1003",
		"Tests are not in alphabetical order",
		"Move the test '{0}' before '{1}' to keep the alphabetical order",
		StructureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"In a sorted class, a test is easy to find and new tests do not all end up at the end.",
		HelpLink + "grt1003");

	public static readonly DiagnosticDescriptor UnsealedTestClass = new(
		"GRT1004",
		"Test class is not sealed",
		"Seal the test class '{0}'",
		StructureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A sealed class shows that no other test class inherits its tests.",
		HelpLink + "grt1004");

	public static readonly DiagnosticDescriptor MemberBetweenTests = new(
		"GRT1005",
		"Another member is between the tests",
		"Move '{0}' behind the last test of the class",
		StructureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Tests without other members between them are easier to read and to find.",
		HelpLink + "grt1005");

	public static readonly DiagnosticDescriptor SeveralTestClasses = new(
		"GRT1006",
		"File contains several test classes",
		"Move the test class '{0}' into its own file",
		StructureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: false,
		"A test class is easy to find when it has a file of its own.",
		HelpLink + "grt1006");

	public static readonly DiagnosticDescriptor CommentInTest = new(
		"GRT2001",
		"Comment in a test",
		"Move this comment in the test '{0}' into its name or the reason of an assertion",
		ReadabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A failed test shows its name and the reason of the assertion, but not a comment.",
		HelpLink + "grt2001");

	public static readonly DiagnosticDescriptor BlankLineBeforeAssertion = new(
		"GRT2002",
		"No empty line before the first assertion",
		"Add an empty line before the first assertion of the test '{0}'",
		ReadabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"An empty line shows where the assertions of a test start.",
		HelpLink + "grt2002");

	public static readonly DiagnosticDescriptor ExceptionWithoutDetails = new(
		"GRT2003",
		"Expected exception is not checked further",
		"Check the message of the expected exception, for example with 'WithMessage'",
		ReadabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A test that only expects the type also succeeds when the code fails for another reason.",
		HelpLink + "grt2003");

	public static readonly DiagnosticDescriptor DelayInTest = new(
		"GRT3001",
		"Test waits for real time",
		"'{0}' lets the test '{1}' wait for real time",
		ReliabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A real delay makes a test slow, and it can still be too short on a busy build server.",
		HelpLink + "grt3001");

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
