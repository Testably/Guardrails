using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class SeveralTestClassesAnalyzerTests
{
	[Test]
	[Arguments("class ATests { [Test] public void X() { } }")]
	[Arguments("class ATests { [Test] public void X() { } class Helper { void Y() { } } }")]
	[Arguments("class ATests { void Helper() { } class BTests { [Test] public void X() { } } }")]
	[Arguments("class Helper { void Y() { } }")]
	public async Task WhenFileHasOneTestClass_ShouldNotBeReported(string source)
		=> await AnalyzerVerifier<SeveralTestClassesAnalyzer>.VerifyAsync(source);

	[Test]
	[Arguments("class ATests { [Test] public void X() { } } class [|BTests|] { [Test] public void X() { } }")]
	[Arguments("class ATests { [Test] public void X() { } class [|BTests|] { [Test] public void X() { } } }")]
	[Arguments("class ATests { class BTests { [Test] public void X() { } } "
	           + "class [|CTests|] { [Test] public void X() { } } class [|DTests|] { [Test] public void X() { } } }")]
	[Arguments("namespace A { class ATests { [Test] public void X() { } } } "
	           + "namespace B { class [|BTests|] { [Test] public void X() { } } }")]
	public async Task WhenFileHasSeveralTestClasses_ShouldReportTheOthers(string source)
		=> await AnalyzerVerifier<SeveralTestClassesAnalyzer>.VerifyAsync(source);

	[Test]
	public async Task WhenFileHasSeveralTestClasses_ShouldReportTheName()
		=> await AnalyzerVerifier<SeveralTestClassesAnalyzer>.VerifyAsync(
			"class ATests { [Test] public void X() { } } class {|#0:BTests|} { [Test] public void X() { } }",
			expected: new DiagnosticResult(DiagnosticDescriptors.SeveralTestClasses)
				.WithLocation(0)
				.WithArguments("BTests"));
}
