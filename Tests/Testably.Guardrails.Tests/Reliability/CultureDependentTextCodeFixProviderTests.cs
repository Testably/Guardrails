using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Reliability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Reliability;

public sealed class CultureDependentTextCodeFixProviderTests
{
	[Test]
	[Arguments("\"a\" + [|number|] + \"b\"", "\"a\" + number.ToString(CultureInfo.InvariantCulture) + \"b\"")]
	[Arguments("\"a\" + [|1.5|]", "\"a\" + 1.5.ToString(CultureInfo.InvariantCulture)")]
	[Arguments("\"a\" + [|-number|]", "\"a\" + (-number).ToString(CultureInfo.InvariantCulture)")]
	[Arguments("\"a\" + ([|number + 1|])", "\"a\" + (number + 1).ToString(CultureInfo.InvariantCulture)")]
	[Arguments("\"a\" + [|nullable|]", "\"a\" + nullable?.ToString(CultureInfo.InvariantCulture)")]
	[Arguments("\"a\" + [|DateTime.Now|]", "\"a\" + DateTime.Now.ToString(CultureInfo.InvariantCulture)")]
	[Arguments("\"a\" + [|Math.Abs(number)|]", "\"a\" + Math.Abs(number).ToString(CultureInfo.InvariantCulture)")]
	[Arguments("\"a\" + [|numbers[0]|]", "\"a\" + numbers[0].ToString(CultureInfo.InvariantCulture)")]
	public async Task WhenConcatenated_ShouldConvertTheValue(string expression, string expected)
		=> await Fix(expression, expected);

	[Test]
	public async Task WhenCreateIsNotAvailable_ShouldUseFormattableString()
		=> await CodeFixVerifier<CultureDependentTextAnalyzer, CultureDependentTextCodeFixProvider>.VerifyAsync(
			Create("using System.Linq;", "$\"{[|number|]}\""),
			Create("using System;\nusing System.Linq;", "FormattableString.Invariant($\"{number}\")"),
			ReferenceAssemblies.NetStandard.NetStandard20);

	[Test]
	[Arguments("$\"{[|number|]} and {[|nullable|]:N}\"",
		"string.Create(CultureInfo.InvariantCulture, $\"{number} and {nullable:N}\")")]
	[Arguments("$\"{\"a\" + [|number|]}\"", "$\"{\"a\" + number.ToString(CultureInfo.InvariantCulture)}\"")]
	public async Task WhenInterpolated_ShouldCreateWithCulture(string expression, string expected)
		=> await Fix(expression, expected);

	[Test]
	public async Task WhenNested_ShouldFixAll()
		=> await Fix("$\"{[|number|]} {\"a\" + [|number|] + $\"{[|nullable|]}\" + [|1.5|]}\"",
			"string.Create(CultureInfo.InvariantCulture, $\"{number} {\"a\" + number.ToString(CultureInfo.InvariantCulture)"
			+ " + string.Create(CultureInfo.InvariantCulture, $\"{nullable}\")"
			+ " + 1.5.ToString(CultureInfo.InvariantCulture)}\")");

	[Test]
	public async Task WhenOnSeveralLines_ShouldKeepThem()
		=> await Fix("\"a\"\n\t\t       // why\n\t\t       + [|number|] // because\n\t\t       + \"b\"",
			"\"a\"\n\t\t       // why\n\t\t       + number.ToString(CultureInfo.InvariantCulture) // because\n\t\t       + \"b\"");

	private static async Task Fix(string expression, string expected)
		=> await CodeFixVerifier<CultureDependentTextAnalyzer, CultureDependentTextCodeFixProvider>.VerifyAsync(
			Create("using System;", expression),
			Create("using System;\nusing System.Globalization;", expected));

	private static string Create(string usings, string expression)
		=> $$"""
		     {{usings}}

		     class MyClass
		     {
		     	string MyMethod(double number, double? nullable, double[] numbers)
		     		=> {{expression}};
		     }
		     """;
}
