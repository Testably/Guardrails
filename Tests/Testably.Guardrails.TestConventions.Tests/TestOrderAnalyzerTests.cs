using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.CodeFixers;
using Testably.Guardrails.TestConventions.Tests.Verifiers;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class TestOrderAnalyzerTests
{
	[Test]
	public async Task WhenDirectivesAreBetween_ShouldSortEachGroup()
		=> await Fix(
			"""
			class MyTests
			{
				[Test] public void D() { }
				[Test] public void [|C|]() { }
			#if DEBUG
				[Test] public void X() { }
			#else

				[Test] public void B() { }

				// About A
				[Test] public void A()
				{
			#if DEBUG
					int x;
			#endif
				}
			#endif
			}
			""",
			"""
			class MyTests
			{
				[Test] public void C() { }
				[Test] public void D() { }
			#if DEBUG
				[Test] public void X() { }
			#else

				// About A
				[Test] public void A()
				{
			#if DEBUG
					int x;
			#endif
				}

				[Test] public void B() { }
			#endif
			}
			""");

	[Test]
	public async Task WhenNotSorted_ShouldReportTheFirst()
		=> await AnalyzerVerifier<TestOrderAnalyzer>.VerifyAsync(
			"""
			class MyTests
			{
				[Test] public void A() { }
				[Test] public void D() { }
				[Test] public void C() { }
				[Test] public void {|#0:B|}() { }
			}
			""",
			expected: new DiagnosticResult(DiagnosticDescriptors.TestOrder)
				.WithLocation(0)
				.WithArguments("B", "D"));

	[Test]
	public async Task WhenNotSorted_ShouldSortOnlyTheTests()
		=> await Fix(
			"""
			class MyTests
			{
				private int _field;
				/// <summary>C</summary>
				[Test]
				public void C() { }

				// Helper
				private void Helper() { }

				[Test]
				public void B(int value) { }

				[Test]
				public void B() { } // B

				/* A */

				[Test]
				public void [|A|]() { }

				class NestedTests
				{
					[Test] public void E() { }
					[Test] public void [|D|]() { }
				}
			}
			""",
			"""
			class MyTests
			{
				private int _field;
				/* A */

				[Test]
				public void A() { }

				// Helper
				private void Helper() { }

				[Test]
				public void B(int value) { }

				[Test]
				public void B() { } // B

				/// <summary>C</summary>
				[Test]
				public void C() { }

				class NestedTests
				{
					[Test] public void D() { }
					[Test] public void E() { }
				}
			}
			""");

	[Test]
	[Arguments("[Test] public void WhenA_X() { } [Test] public void WhenAb() { } [Test] public void WhenB() { }")]
	[Arguments("[Test] public void WhenA() { } [Test] public void WhenA_X() { }")]
	[Arguments("[Test] public void B() { } public void A() { }")]
	[Arguments("[Test] public void B() { }\n#region X\n[Test] public void A() { }\n#endregion\n")]
	[Arguments("")]
	public async Task WhenSorted_ShouldNotBeReported(string members)
		=> await AnalyzerVerifier<TestOrderAnalyzer>.VerifyAsync($"class MyTests {{ {members} }}");

	private static async Task Fix(string source, string fixedSource)
		=> await CodeFixVerifier<TestOrderAnalyzer, TestOrderCodeFixProvider>
			.VerifyAsync(TestSource.Create(source), TestSource.Create(fixedSource));
}
