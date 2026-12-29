using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.CodeFixers;
using Testably.Guardrails.TestConventions.Tests.Verifiers;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class UnsealedTestClassAnalyzerTests
{
	[Test]
	public async Task WhenNotSealed_ShouldReportTheName()
		=> await AnalyzerVerifier<UnsealedTestClassAnalyzer>.VerifyAsync(
			"class {|#0:MyTests|} { [Test] public void MyTest() { } }",
			expected: new DiagnosticResult(DiagnosticDescriptors.UnsealedTestClass)
				.WithLocation(0)
				.WithArguments("MyTests"));

	[Test]
	public async Task WhenNotSealed_ShouldSealIt()
		=> await CodeFixVerifier<UnsealedTestClassAnalyzer, UnsealedTestClassCodeFixProvider>.VerifyAsync(
			TestSource.Create(
				"""
				/// <summary>First</summary>
				class [|FirstTests|] { [Test] public void MyTest() { } }
				public class [|SecondTests|] { [Test] public void MyTest() { } }
				public partial class [|ThirdTests|]
				{
					[Test] public void MyTest() { }
					public class [|NestedTests|] { [Test] public void MyTest() { } }
				}
				partial class ThirdTests { }
				partial record [|FourthTests|] { [Test] public void MyTest() { } }
				"""),
			TestSource.Create(
				"""
				/// <summary>First</summary>
				sealed class FirstTests { [Test] public void MyTest() { } }
				public sealed class SecondTests { [Test] public void MyTest() { } }
				public sealed partial class ThirdTests
				{
					[Test] public void MyTest() { }
					public sealed class NestedTests { [Test] public void MyTest() { } }
				}
				partial class ThirdTests { }
				sealed partial record FourthTests { [Test] public void MyTest() { } }
				"""));

	[Test]
	[Arguments("sealed class MyTests { [Test] public void MyTest() { } }")]
	[Arguments("abstract class MyTests { [Test] public void MyTest() { } }")]
	[Arguments("static class MyTests { [Test] public static void MyTest() { } }")]
	[Arguments("class MyTests { [Test] public virtual void MyTest() { } }")]
	[Arguments("class MyTests { [Test] public void MyTest() { } } sealed class DerivedTests : MyTests;")]
	[Arguments("class MyTests<T> { [Test] public void MyTest() { } } sealed class DerivedTests : MyTests<int>;")]
	[Arguments("class MyTests { [Test] public void MyTest() { } class Outer { class Inner : MyTests; } }")]
	[Arguments("class MyClass { public void MyMethod() { } }")]
	public async Task WhenSealedOrNotPossible_ShouldNotBeReported(string source)
		=> await AnalyzerVerifier<UnsealedTestClassAnalyzer>.VerifyAsync(source);
}
