using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.TestConventions.CodeFixers;
using Testably.Guardrails.TestConventions.Tests.Verifiers;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class MemberBetweenTestsAnalyzerTests
{
	[Test]
	[Arguments("[Test] public void A() { } [Test] public void B() { }")]
	[Arguments("void X() { } [Test] public void A() { } [Test] public void B() { } int Y => 1;")]
	[Arguments("void X() { } int _y; void Z() { }")]
	[Arguments("void X() { } [Test] public void A() { } int _y;")]
	public async Task WhenTestsAreNextToEachOther_ShouldNotBeReported(string members)
		=> await AnalyzerVerifier<MemberBetweenTestsAnalyzer>.VerifyAsync($"class MyTests {{ {members} }}");

	[Test]
	[Arguments("static void [|X|]() { }", "static void X() { }")]
	[Arguments("static int [|X|] => 1;", "static int X => 1;")]
	[Arguments("class [|X|] { }", "class X { }")]
	[Arguments("int [|_x|], _y;", "int _x, _y;")]
	[Arguments("event Action [|X|];", "event Action X;")]
	[Arguments("[|public|] MyTests() { }", "public MyTests() { }")]
	public async Task WhenMemberIsBetweenTests_ShouldMoveIt(string member, string expected)
		=> await Fix(
			$$"""
			  class MyTests
			  {
			  	[Test]
			  	public void A() { }

			  	/// <summary>Helps</summary>
			  	{{member}}

			  	[Test]
			  	public void B() { }
			  	void Last() { }
			  }
			  """,
			$$"""
			  class MyTests
			  {
			  	[Test]
			  	public void A() { }

			  	[Test]
			  	public void B() { }

			  	/// <summary>Helps</summary>
			  	{{expected}}
			  	void Last() { }
			  }
			  """);

	[Test]
	public async Task WhenMultipleMembersAreBetweenTests_ShouldMoveAll()
		=> await Fix(
			"""
			class MyTests
			{
				void First() { }

				[Test] public void A() { }

				void [|X|]() { }

				[Test] public void B() { }

				void Y() { }

				[Test] public void C() { }
			}
			""",
			"""
			class MyTests
			{
				void First() { }

				[Test] public void A() { }

				[Test] public void B() { }

				[Test] public void C() { }

				void X() { }

				void Y() { }
			}
			""");

	[Test]
	public async Task WhenMemberIsBetweenTests_ShouldReportItsName()
		=> await AnalyzerVerifier<MemberBetweenTestsAnalyzer>.VerifyAsync(
			"class MyTests { [Test] public void A() { } void {|#0:X|}() { } [Test] public void B() { } }",
			expected: new DiagnosticResult(DiagnosticDescriptors.MemberBetweenTests)
				.WithLocation(0)
				.WithArguments("X"));

	[Test]
	public async Task WhenMemberHasDirective_ShouldNotBeFixed()
		=> await VerifyNoFix(
			"""
			class MyTests
			{
				[Test] public void A() { }
			#region Helpers
				void [|X|]() { }
			#endregion
				[Test] public void B() { }
			}
			""");

	private static async Task Fix(string source, string fixedSource)
		=> await CodeFixVerifier<MemberBetweenTestsAnalyzer, MemberBetweenTestsCodeFixProvider>
			.VerifyAsync(TestSource.Create(source), TestSource.Create(fixedSource));

	private static async Task VerifyNoFix(string source)
		=> await CodeFixVerifier<MemberBetweenTestsAnalyzer, MemberBetweenTestsCodeFixProvider>
			.VerifyNoFixAsync(TestSource.Create(source));
}
