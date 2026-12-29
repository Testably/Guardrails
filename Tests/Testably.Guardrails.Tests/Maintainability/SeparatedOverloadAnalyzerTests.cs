using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class SeparatedOverloadAnalyzerTests
{
	[Test]
	[Arguments("class")]
	[Arguments("struct")]
	[Arguments("record")]
	[Arguments("record struct")]
	public async Task WhenSeparated_ShouldMoveIt(string type)
		=> await Fix(
			$$"""
			  {{type}} MyType
			  {
			  	/// <summary>First</summary>
			  	void A() { }

			  	int B => 1;

			  	/// <summary>Second</summary>
			  	void [|A|](int value) { }

			  	int C => 1;
			  }
			  """,
			$$"""
			  {{type}} MyType
			  {
			  	/// <summary>First</summary>
			  	void A() { }

			  	/// <summary>Second</summary>
			  	void A(int value) { }

			  	int B => 1;

			  	int C => 1;
			  }
			  """);

	[Test]
	public async Task WhenSeparatedInBlocks_ShouldOnlyReportTheFirstOfEach()
		=> await AnalyzerVerifier<SeparatedOverloadAnalyzer>.VerifyAsync(
			"""
			class MyClass
			{
				void A() { }
				int B => 1;
				void {|#0:A|}(int value) { }
				void A(long value) { }
				int C => 1;
				void {|#1:A|}<T>(T value) { }
			}
			""",
			expected:
			[
				new DiagnosticResult(DiagnosticDescriptors.SeparatedOverload).WithLocation(0).WithArguments("A"),
				new DiagnosticResult(DiagnosticDescriptors.SeparatedOverload).WithLocation(1).WithArguments("A"),
			]);

	[Test]
	public async Task WhenConstructorIsSeparated_ShouldMoveIt()
		=> await Fix(
			"""
			class MyClass
			{
				public MyClass() { }
				void A() { }
				static MyClass() { }
				public [|MyClass|](int value) { }
			}
			""",
			"""
			class MyClass
			{
				public MyClass() { }
				public MyClass(int value) { }
				void A() { }
				static MyClass() { }
			}
			""");

	[Test]
	public async Task WhenAccessibilityIsImplicit_ShouldCompareIt()
		=> await Fix(
			"""
			interface IMyInterface
			{
				void A();
				void B();
				public void [|A|](int value);
			}
			""",
			"""
			interface IMyInterface
			{
				void A();
				public void A(int value);
				void B();
			}
			""");

	[Test]
	[Arguments("void A() { } void A(int value) { } void B() { }")]
	[Arguments("public void A() { } void B() { } private void A(int value) { }")]
	[Arguments("public void A() { } void A(int value) { } public void A(long value) { }")]
	[Arguments("public MyClass() { } MyClass(int value) { } public MyClass(long value) { }")]
	[Arguments("protected internal void A() { } void B() { } internal void A(int value) { }")]
	[Arguments("void A() { } void B() { } static void A(int value) { }")]
	[Arguments("interface I { void A(); } class C : I { void A(int value) { } void B() { } void I.A() { } }")]
	[Arguments("void A() { } class Inner { void A(int value) { } }")]
	[Arguments("void A() { } } partial class MyClass { void B() { } void A(int value) { }")]
	public async Task WhenAdjacentOrDifferent_ShouldNotBeReported(string members)
		=> await AnalyzerVerifier<SeparatedOverloadAnalyzer>.VerifyAsync(
			$$"""
			  partial class MyClass { {{members}} }
			  """);

	[Test]
	[Arguments("#if !NONE\n\tint B => 1;\n#endif\n\tvoid [|A|](int value) { }")]
	[Arguments("int B => 1;\n#region Other\n\tvoid [|A|](int value) { }\n#endregion")]
	public async Task WhenDirectiveIsBetween_ShouldNotMoveIt(string members)
		=> await CodeFixVerifier<SeparatedOverloadAnalyzer, SeparatedOverloadCodeFixProvider>.VerifyNoFixAsync(
			$"class MyClass\n{{\n\tvoid A() {{ }}\n{members}\n}}");

	[Test]
	public async Task WhenSeveralAreSeparated_ShouldMoveAll()
		=> await Fix(
			"""
			class MyClass
			{
				void A() { }
				void B() { }
				void [|A|](int value) { }
				void [|B|](int value) { }
				void [|A|](string value) { }

				class Nested
				{
					void A() { }
					void B() { }
					void [|A|](int value) { }
				}

				void [|B|](string value) { }
			}
			""",
			"""
			class MyClass
			{
				void A() { }
				void A(int value) { }
				void A(string value) { }
				void B() { }
				void B(int value) { }

				void B(string value) { }

				class Nested
				{
					void A() { }
					void A(int value) { }
					void B() { }
				}
			}
			""");

	private static async Task Fix(string source, string fixedSource)
		=> await CodeFixVerifier<SeparatedOverloadAnalyzer, SeparatedOverloadCodeFixProvider>
			.VerifyAsync(source, fixedSource);
}
