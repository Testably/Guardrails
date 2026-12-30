using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class SeveralDeclarationsAnalyzerTests
{
	[Test]
	[Arguments("int a = 1, [|b|] = a;", "int a = 1;\n\t\tint b = a;")]
	[Arguments("int a, [|b|], c;", "int a;\n\t\tint b;\n\t\tint c;")]
	[Arguments("int a = 1,\n\t\t\t[|b|] = 2; // both", "int a = 1;\n\t\tint b = 2; // both")]
	[Arguments("const int A = 1, [|B|] = 2;", "const int A = 1;\n\t\tconst int B = 2;")]
	[Arguments("using Stream a = null, [|b|] = null;", "using Stream a = null;\n\t\tusing Stream b = null;")]
	[Arguments("int a, [|b|]; int c, [|d|];", "int a;\n\t\tint b; int c;\n\t\tint d;")]
	public async Task WhenVariablesAreTogether_ShouldSeparateThem(string statement, string expected)
		=> await CodeFixVerifier<SeveralDeclarationsAnalyzer, SeveralDeclarationsCodeFixProvider>
			.VerifyAsync(CreateMethod(statement), CreateMethod(expected));

	[Test]
	[Arguments("private readonly int _a = 1, [|_b|] = 2;", "private readonly int _a = 1;\n\tprivate readonly int _b = 2;")]
	[Arguments("/// <summary>Both</summary>\n\tpublic event Action A, [|B|];",
		"/// <summary>Both</summary>\n\tpublic event Action A;\n\tpublic event Action B;")]
	public async Task WhenMembersAreTogether_ShouldSeparateThem(string member, string expected)
		=> await CodeFixVerifier<SeveralDeclarationsAnalyzer, SeveralDeclarationsCodeFixProvider>
			.VerifyAsync(Create(member), Create(expected));

	[Test]
	[Arguments("[Obsolete] int _a, [|_b|];")]
	[Arguments("int _a, /* why */ [|_b|];")]
	[Arguments("int _a,\n#if DEBUG\n#endif\n[|_b|];")]
	public async Task WhenDeclarationHasCommentOrAttribute_ShouldNotBeFixed(string member)
		=> await CodeFixVerifier<SeveralDeclarationsAnalyzer, SeveralDeclarationsCodeFixProvider>
			.VerifyNoFixAsync(Create(member));

	[Test]
	[Arguments("int a = 1; int b = 2;")]
	[Arguments("for (int i = 0, j = 1; i < j; i++) { }")]
	[Arguments("(int a, int b) = (1, 2);")]
	public async Task WhenDeclarationsAreSeparate_ShouldNotBeReported(string statement)
		=> await AnalyzerVerifier<SeveralDeclarationsAnalyzer>.VerifyAsync(CreateMethod(statement));

	[Test]
	public async Task WhenVariablesAreTogether_ShouldReportTheSecond()
		=> await AnalyzerVerifier<SeveralDeclarationsAnalyzer>.VerifyAsync(
			CreateMethod("int a, {|#0:b|}, c;"),
			expected: new DiagnosticResult(DiagnosticDescriptors.SeveralDeclarations)
				.WithLocation(0)
				.WithArguments("b"));

	private static string CreateMethod(string statement)
		=> Create($"void MyMethod()\n\t{{\n\t\t{statement}\n\t}}");

	private static string Create(string member)
		=> $"using System;\nusing System.IO;\n\nclass MyClass\n{{\n\t{member}\n}}";
}
