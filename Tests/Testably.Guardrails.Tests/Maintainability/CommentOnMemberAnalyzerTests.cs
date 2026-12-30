using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class CommentOnMemberAnalyzerTests
{
	[Test]
	[Arguments("class B { }")]
	[Arguments("struct B { }")]
	[Arguments("interface B { }")]
	[Arguments("enum B { }")]
	[Arguments("record B;")]
	[Arguments("record struct B;")]
	[Arguments("delegate void B();")]
	[Arguments("int _b;")]
	[Arguments("event System.Action B;")]
	[Arguments("event System.Action B { add { } remove { } }")]
	[Arguments("int B => 1;")]
	[Arguments("int this[int index] => 1;")]
	[Arguments("void B() { }")]
	[Arguments("[System.Obsolete] void B() { }")]
	[Arguments("public static A operator +(A a, A b) => a;")]
	[Arguments("public static implicit operator int(A a) => 1;")]
	[Arguments("A() { }")]
	[Arguments("~A() { }")]
	public async Task WhenMemberHasComment_ShouldWriteRemarks(string member)
		=> await Fix($"class A\n{{\n\t[|// The reason|]\n\t{member}\n}}",
			$"class A\n{{\n\t/// <remarks>\n\t///     The reason\n\t/// </remarks>\n\t{member}\n}}");

	[Test]
	public async Task WhenCommentHasSeveralLines_ShouldKeepThem()
		=> await Fix(
			"""
			enum A
			{
				// Another comment

				[|// Less than a < b
				//
				// & more|]
				B,
			}
			""",
			"""
			enum A
			{
				// Another comment

				/// <remarks>
				///     Less than a &lt; b
				///
				///     &amp; more
				/// </remarks>
				B,
			}
			""");

	[Test]
	[Arguments("/// <summary>B</summary>\n\t[|// The reason|]\n\tint _b;")]
	[Arguments("[|/* The reason */|]\n\tint _b;")]
	public async Task WhenCommentCannotBeConverted_ShouldNotBeFixed(string member)
		=> await CodeFixVerifier<CommentOnMemberAnalyzer, CommentOnMemberCodeFixProvider>
			.VerifyNoFixAsync($"class A\n{{\n\t{member}\n}}");

	[Test]
	[Arguments("/// <summary>B</summary>\nint _b;")]
	[Arguments("/** <summary>B</summary> */\nint _b;")]
	[Arguments("// A group of fields\n\nint _b;")]
	[Arguments("int _b; // The reason")]
	[Arguments("//\nint _b;")]
	[Arguments("// ReSharper disable once All\nint _b;")]
	[Arguments("// language=json\nconst string B = \"{}\";")]
	[Arguments("// The reason\n#pragma warning disable CS0169\nint _b;")]
	[Arguments("void B()\n{\n// The reason\nint c;\n}")]
	public async Task WhenCommentIsNotOnMember_ShouldNotBeReported(string member)
		=> await AnalyzerVerifier<CommentOnMemberAnalyzer>.VerifyAsync($"class A\n{{\n{member}\n}}");

	private static async Task Fix(string source, string fixedSource)
		=> await CodeFixVerifier<CommentOnMemberAnalyzer, CommentOnMemberCodeFixProvider>
			.VerifyAsync(source, fixedSource);
}
