using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.CodeFixers;
using Testably.Guardrails.TestConventions.Tests.Verifiers;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class BlankLineBeforeAssertionAnalyzerTests
{
	private const string Assertions =
		"""

		static class Expect { public static Task<object> That(object x) => null; public static Task ThatAll(object x) => null; public static Task ThatAny(object x) => null; public static void Other(object x) { } }
		static class Assert { public static void Equal(object x) { } }
		static class CollectionAssert { public static int Check(object x) => 1; }
		static class Extensions { public static object Should(this object x) => x; }
		class Helper { public object Should() => null; public void That(object x) { } }
		""";

	[Test]
	[Arguments("await Expect.That(x);")]
	[Arguments("await Expect.ThatAll(Expect.That(x));")]
	[Arguments("await Expect.ThatAny(x);")]
	[Arguments("Assert.Equal(x);")]
	[Arguments("int y = CollectionAssert.Check(x);")]
	[Arguments("object y = await Expect.That(x);")]
	[Arguments("x = await Expect.That(x);")]
	[Arguments("x.Should().ToString();")]
	public async Task WhenMissing_ShouldAddIt(string assertion)
		=> await CodeFixVerifier<BlankLineBeforeAssertionAnalyzer, BlankLineBeforeAssertionCodeFixProvider>
			.VerifyAsync(
				Source($"object x = 1;\n\t\t[|{assertion}|]\n\t\tawait Expect.That(x);"),
				Source($"object x = 1;\n\n\t\t{assertion}\n\t\tawait Expect.That(x);"));

	[Test]
	public async Task WhenMissing_ShouldReportTheTest()
		=> await AnalyzerVerifier<BlankLineBeforeAssertionAnalyzer>.VerifyAsync(
			"class MyTests { [Test] public void MyTest() { int x = 1;\n{|#0:Assert.Equal(x);|} } }" + Assertions,
			expected: new DiagnosticResult(DiagnosticDescriptors.BlankLineBeforeAssertion)
				.WithLocation(0)
				.WithArguments("MyTest"));

	[Test]
	public async Task WhenMissingBeforeComment_ShouldAddItBeforeTheComment()
		=> await CodeFixVerifier<BlankLineBeforeAssertionAnalyzer, BlankLineBeforeAssertionCodeFixProvider>
			.VerifyAsync(
				Source("object x = 1; // one\n\t\t// two\n\t\t[|Assert.Equal(x);|]"),
				Source("object x = 1; // one\n\n\t\t// two\n\t\tAssert.Equal(x);"));

	[Test]
	[Arguments("object x = 1;\n\n\t\tAssert.Equal(x);\n\t\tAssert.Equal(x);")]
	[Arguments("object x = 1;\n\t\t\n\t\t// comment\n\t\tAssert.Equal(x);")]
	[Arguments("Assert.Equal(1);\n\t\tAssert.Equal(1);")]
	[Arguments("int x = 1; Assert.Equal(x);")]
	[Arguments("int x = 1;\n\t\tvoid Act() { Assert.Equal(x); }\n\n\t\tAssert.Equal(x);")]
	[Arguments("int x = 1;\n\t\tAction act = () => Assert.Equal(x);\n\n\t\tAssert.Equal(x);")]
	[Arguments("int x = 1;\n\t\tif (x > 0)\n\t\t{\n\t\t\tAssert.Equal(x);\n\t\t}")]
	[Arguments("int x = 1;\n#if !DEBUG\n\t\tAssert.Equal(x);\n#endif\n")]
	[Arguments("int x = 1;\n\t\tExpect.Other(x);")]
	[Arguments("int x = 1;\n\t\tTask y = Expect.That(x);\n\n\t\tawait y;")]
	[Arguments("int x = 1;\n\t\tTask y;\n\t\ty = Expect.That(x);\n\n\t\tawait y;")]
	[Arguments("int x = 1;\n\t\t_ = Expect.That(x);\n\n\t\tawait Expect.That(x);")]
	[Arguments("int x = 1;\n\t\tnew Helper().That(x);\n\t\tnew Helper().Should();")]
	public async Task WhenNotMissing_ShouldNotBeReported(string body)
		=> await AnalyzerVerifier<BlankLineBeforeAssertionAnalyzer>.VerifyAsync(
			$"class MyTests {{ [Test] public async Task MyTest() {{ {body} }} }}{Assertions}");

	[Test]
	[Arguments("public void MyMethod() { int x = 1;\nAssert.Equal(x); }")]
	[Arguments("[Test] public void MyMethod() => Assert.Equal(1);")]
	public async Task WhenNoTestOrNoBody_ShouldNotBeReported(string member)
		=> await AnalyzerVerifier<BlankLineBeforeAssertionAnalyzer>.VerifyAsync(
			$"class MyTests {{ {member} }}{Assertions}");

	private static string Source(string body)
		=> TestSource.Create(
			$"class MyTests\n{{\n\t[Test]\n\tpublic async Task MyTest()\n\t{{\n\t\t{body}\n\t}}\n}}{Assertions}");
}
