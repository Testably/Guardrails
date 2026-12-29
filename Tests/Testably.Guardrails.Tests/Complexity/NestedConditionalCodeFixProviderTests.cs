using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Complexity;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Complexity;

public sealed class NestedConditionalCodeFixProviderTests
{
	[Test]
	[Arguments("a ? 1 : [|b ? 2 : 3|]")]
	[Arguments("a\n\t\t\t? 1\n\t\t\t: [|b\n\t\t\t\t? 2\n\t\t\t\t: 3|]")]
	public async Task WhenChain_ShouldWriteOneConditionPerLine(string expression)
		=> await Fix($"\t\treturn {expression};", "\t\treturn a ? 1\n\t\t\t: b ? 2\n\t\t\t: 3;");

	[Test]
	public async Task WhenChainIsLonger_ShouldFixItCompletely()
		=> await Fix("\t\tint value = a ? 1 : [|b ? 2 : a && b ? 3 : 4|];\n\t\treturn value;",
			"\t\tint value = a ? 1\n\t\t\t: b ? 2\n\t\t\t: a && b ? 3\n\t\t\t: 4;\n\t\treturn value;");

	[Test]
	public async Task WhenChainsAreNextToEachOther_ShouldFixAll()
		=> await Fix("\t\treturn (a ? 1 : [|b ? 2 : 3|])\n\t\t\t+ (a ? 1 : [|b ? 2 : 3|]);",
			"\t\treturn (a ? 1\n\t\t\t: b ? 2\n\t\t\t: 3)\n\t\t\t+ (a ? 1\n\t\t\t\t: b ? 2\n\t\t\t\t: 3);");

	[Test]
	public async Task WhenIndentedWithSpaces_ShouldUseSpaces()
		=> await Fix("        return a ? 1 : [|b ? 2 : 3|];",
			"        return a ? 1\n            : b ? 2\n            : 3;");

	[Test]
	[Arguments("a ? [|b ? 1 : 2|] : 3")]
	[Arguments("a ? 1 : ([|b ? 2 : 3|])")]
	[Arguments("([|a ? b : a|]) ? 1 : 2")]
	[Arguments("a ? 1 : [|b ? a ? 2 : 3 : 4|]")]
	[Arguments("a ? 1 /* why */ : [|b ? 2 : 3|]")]
	[Arguments("$\"{(a ? 1 : [|b ? 2 : 3|])}\".Length")]
	public async Task WhenLayoutDoesNotHelp_ShouldNotBeFixed(string expression)
		=> await CodeFixVerifier<NestedConditionalAnalyzer, NestedConditionalCodeFixProvider>
			.VerifyNoFixAsync(Create($"\t\treturn {expression};"));

	private static async Task Fix(string body, string expected)
		=> await CodeFixVerifier<NestedConditionalAnalyzer, NestedConditionalCodeFixProvider>.VerifyAsync(
			Create(body), Create(expected));

	private static string Create(string body)
		=> $"class MyClass\n{{\n\tint MyMethod(bool a, bool b)\n\t{{\n{body}\n\t}}\n}}";
}
