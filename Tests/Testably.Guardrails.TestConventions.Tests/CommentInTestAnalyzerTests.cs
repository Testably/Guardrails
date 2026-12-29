using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class CommentInTestAnalyzerTests
{
	[Test]
	[Arguments("{ [|// Arrange|]\nint x = 1; // Act\n }")]
	[Arguments("{ int x = 1; [|/* why */|] }")]
	[Arguments("{ try { } catch { throw; [|// why|]\n } }")]
	[Arguments("{ void Act() { [|// why|]\n } Act(); }")]
	[Arguments("=> [|// why|]\nMath.Abs(1);")]
	public async Task WhenCommentIsInTest_ShouldReportTheFirst(string body)
		=> await AnalyzerVerifier<CommentInTestAnalyzer>.VerifyAsync(
			$"class MyTests {{ [Test] public void MyTest() {body} }}");

	[Test]
	public async Task WhenCommentIsInTest_ShouldReportTheTest()
		=> await AnalyzerVerifier<CommentInTestAnalyzer>.VerifyAsync(
			"class MyTests { [Test] public void MyTest() { {|#0:/* why */|} } }",
			expected: new DiagnosticResult(DiagnosticDescriptors.CommentInTest)
				.WithLocation(0)
				.WithArguments("MyTest"));

	[Test]
	[Arguments("[Test] public void MyTest() { string x = \"// no comment\"; }")]
	[Arguments("// why\n[Test] public void MyTest() { }")]
	[Arguments("/// <summary>why</summary>\n[Test] public void MyTest() { }")]
	[Arguments("public void Helper() { /* why */ }")]
	[Arguments("[Test] public void MyTest() { try { } catch { /* why */ } }")]
	[Arguments("[Test] public void MyTest()\n{\n// why\n#pragma warning disable CS0219\nint x = 1;\n}")]
	[Arguments("[Test] public void MyTest()\n{\n#pragma warning disable CS0219 // why\nint x = 1;\n}")]
	[Arguments("[Test] public void MyTest()\n{\n// ReSharper disable once All\nint x = 1;\n}")]
	[Arguments("[Test] public void MyTest() { string x = /* language=json */ \"{}\"; }")]
	[Arguments("[Test] public void MyTest() { string x = /*lang=json,strict*/ \"{}\"; }")]
	[Arguments("[Test] public extern void MyTest();")]
	public async Task WhenCommentIsAllowed_ShouldNotBeReported(string member)
		=> await AnalyzerVerifier<CommentInTestAnalyzer>.VerifyAsync($"class MyTests {{\n{member}\n}}");
}
