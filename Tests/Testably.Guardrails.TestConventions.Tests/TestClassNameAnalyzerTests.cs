using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class TestClassNameAnalyzerTests
{
	[Test]
	[Arguments("Test")]
	[Arguments("Xunit.Fact")]
	[Arguments("Xunit.Theory")]
	[Arguments("NUnit.Framework.Test")]
	[Arguments("NUnit.Framework.TestCase")]
	[Arguments("NUnit.Framework.TestCaseSource")]
	[Arguments("NUnit.Framework.Theory")]
	[Arguments("Microsoft.VisualStudio.TestTools.UnitTesting.TestMethod")]
	[Arguments("Custom")]
	public async Task WhenClassContainsTest_ShouldBeReported(string attribute)
		=> await AnalyzerVerifier<TestClassNameAnalyzer>.VerifyAsync(
			$$"""
			  class [|MyClass|] { [{{attribute}}] public void MyTest() { } }
			  class CustomAttribute : Xunit.FactAttribute;
			  """);

	[Test]
	[Arguments("class MyClass { public void MyTest() { } }")]
	[Arguments("class MyClassTests { [Test] public void MyTest() { } }")]
	[Arguments("class Tests { [Test] public void MyTest() { } }")]
	[Arguments("class MyClass { class MyTests { [Test] public void MyTest() { } } }")]
	[Arguments("class MyClass { [Other.Test] public void MyTest() { } }")]
	[Arguments("class MyClass { [Other.TestCase] public void MyTest() { } }")]
	[Arguments("class MyClass { [Other.Fact] public void MyTest() { } }")]
	[Arguments("class MyClass { [Other.TestMethod] public void MyTest() { } }")]
	[Arguments("struct MyStruct { [Test] public void MyTest() { } }")]
	public async Task WhenNoTestClassOrNameIsCorrect_ShouldNotBeReported(string source)
		=> await AnalyzerVerifier<TestClassNameAnalyzer>.VerifyAsync(source);

	[Test]
	public async Task WhenPartial_ShouldBeReportedOnce()
		=> await AnalyzerVerifier<TestClassNameAnalyzer>.VerifyAsync(
			"""
			partial class {|#0:MyClass|} { [Test] public void Test1() { } }
			partial class MyClass { [Test] public void Test2() { } }
			""",
			expected: new DiagnosticResult(DiagnosticDescriptors.TestClassName)
				.WithLocation(0)
				.WithArguments("MyClass"));
}
