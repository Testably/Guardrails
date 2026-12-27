using Microsoft.CodeAnalysis;

namespace Testably.Guardrails;

internal static class DiagnosticDescriptors
{
	private const string ComplexityCategory = "Complexity";
	private const string HelpLink = "https://github.com/Testably/Guardrails#";

	public static readonly DiagnosticDescriptor CognitiveComplexity = new(
		"GRD1001",
		"Cognitive complexity is too high",
		"'{0}' has a cognitive complexity of {1}, which exceeds the maximum of {2}",
		ComplexityCategory,
		DiagnosticSeverity.Warning,
		true,
		"Code with many nested branches is hard to understand. Extract methods or use guard clauses.",
		HelpLink + "grd1001");
}
