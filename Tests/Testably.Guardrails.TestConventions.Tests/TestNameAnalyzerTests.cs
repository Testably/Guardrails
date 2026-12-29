using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class TestNameAnalyzerTests
{
	private const string FullPattern =
		"guardrails.test_name_pattern = [<Member>_][With|Without<Arrangement>_][When<Condition>_]Should<Outcome>";

	[Test]
	[Arguments("[<Member>_")]
	[Arguments("<Member>]")]
	[Arguments("]<Member>[")]
	[Arguments("<Member")]
	[Arguments("Should.*")]
	[Arguments("With|<Member>")]
	[Arguments("<Member>*")]
	public async Task WhenPatternIsInvalid_ShouldOnlyReportThePattern(string pattern)
		=> await AnalyzerVerifier<TestNameAnalyzer>.VerifyAsync("class MyTests { [Test] public void x() { } }",
			"guardrails.test_name_pattern = " + pattern,
			new DiagnosticResult(DiagnosticDescriptors.InvalidConfiguration)
				.WithArguments($"'{pattern}' in 'guardrails.test_name_pattern' is no valid pattern, " +
				               "like '[<Context>_]*Should<Outcome>'"));

	[Test]
	public async Task WhenNameDoesNotMatch_ShouldReportNameAndPattern()
		=> await AnalyzerVerifier<TestNameAnalyzer>.VerifyAsync(
			"class MyTests { [Test] public void {|#0:Copy_Throws|}() { } }",
			expected: new DiagnosticResult(DiagnosticDescriptors.TestName)
				.WithLocation(0)
				.WithArguments("Copy_Throws", "[<Context>_]*Should<Outcome>"));

	[Test]
	[Arguments("[|Copy|]")]
	[Arguments("[|Should|]")]
	[Arguments("[|Copy_Should|]")]
	[Arguments("[|CopyShouldThrow|]")]
	[Arguments("[|Copy_shouldThrow|]")]
	[Arguments("[|Copy__ShouldThrow|]")]
	[Arguments("[|Copy_ShouldThrow_OnWindows|]")]
	[Arguments("[|Shouldthrow|]")]
	[Arguments("ShouldThrow")]
	[Arguments("ShouldNotThrow")]
	[Arguments("Should2Throw")]
	[Arguments("Copy_ShouldThrow")]
	[Arguments("Copy_WhenÄnderung_2Files_OnWindows_ShouldThrow")]
	public async Task WithDefaultPattern_ShouldCheckTheOutcome(string name)
		=> await AnalyzerVerifier<TestNameAnalyzer>.VerifyAsync(
			$"class MyTests {{ [Test] public void {name}() {{ }} }}");

	[Test]
	[Arguments("[|Copy_MissingFile_ShouldThrow|]")]
	[Arguments("[|WhenMissing_Copy_ShouldThrow|]")]
	[Arguments("[|Copy_WhenMissing_WithoutFile_ShouldThrow|]")]
	[Arguments("ShouldThrow")]
	[Arguments("Copy_ShouldThrow")]
	[Arguments("WithFile_ShouldThrow")]
	[Arguments("Copy_WithoutFile_ShouldThrow")]
	[Arguments("Copy_WithFile_WhenMissing_ShouldThrow")]
	public async Task WithPattern_ShouldCheckTheOrderOfTheParts(string name)
		=> await AnalyzerVerifier<TestNameAnalyzer>.VerifyAsync(
			$"class MyTests {{ [Test] public void {name}() {{ }} }}", FullPattern);

	[Test]
	public async Task WhenNoTestOrOverride_ShouldNotBeReported()
		=> await AnalyzerVerifier<TestNameAnalyzer>.VerifyAsync(
			"""
			abstract class MyTests
			{
				public MyTests() { }
				public void Helper() { }
				[Test] public abstract void [|Base|]();
			}
			class DerivedTests : MyTests { [Test] public override void Base() { } }
			""");

	[Test]
	public async Task WithRepeatedPlaceholder_ShouldBeFast()
		=> await AnalyzerVerifier<TestNameAnalyzer>.VerifyAsync(
			$"class MyTests {{ [Test] public void [|{new string('A', 200)}_|]() {{ }} }}",
			"guardrails.test_name_pattern = [<Any>]*");
}
