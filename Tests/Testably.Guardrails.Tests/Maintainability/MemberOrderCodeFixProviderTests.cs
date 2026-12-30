using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class MemberOrderCodeFixProviderTests
{
	[Test]
	public async Task ShouldSortTheMembersOfAllTypes()
		=> await CodeFixVerifier<MemberOrderAnalyzer, MemberOrderCodeFixProvider>.VerifyAsync(
			"""
			class MyClass
			{
				public MyClass() { }

				/// <summary>
				///     The first.
				/// </summary>
				private int [|_first|]; // trailing
				private int _second;
				private const int Third = 3;

				private class Nested
				{
					void Method() { }

					int [|Property|] => 1;
				}

				private void Method() { }
			}
			""",
			"""
			class MyClass
			{
				private const int Third = 3;

				/// <summary>
				///     The first.
				/// </summary>
				private int _first; // trailing
				private int _second;

				public MyClass() { }

				private void Method() { }

				private class Nested
				{
					int Property => 1;

					void Method() { }
				}
			}
			""");

	[Test]
	[Arguments("void A() { }\n#region B\n\tint [|B|];\n#endregion")]
	[Arguments("static int A { get; } = 1; static int [|B|] = A;")]
	public async Task WhenOrderMatters_ShouldNotFix(string members)
		=> await CodeFixVerifier<MemberOrderAnalyzer, MemberOrderCodeFixProvider>.VerifyNoFixAsync(
			$$"""
			  class MyClass
			  {
			  	{{members}}
			  }
			  """);
}
