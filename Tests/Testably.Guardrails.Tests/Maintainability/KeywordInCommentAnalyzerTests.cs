using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class KeywordInCommentAnalyzerTests
{
	[Test]
	[Arguments("<c>null!</c>")]
	[Arguments("<c>async void</c>")]
	[Arguments("<c>value</c>")]
	[Arguments("<c>Null</c>")]
	[Arguments("<c></c>")]
	[Arguments("<c><b>null</b></c>")]
	[Arguments("<c>\n/// null\n/// </c>")]
	[Arguments("<c class=\"x\">null</c>")]
	[Arguments("<x:c>null</x:c>")]
	[Arguments("<code>null</code>")]
	[Arguments("<see langword=\"null\" />")]
	[Arguments("null")]
	public async Task WhenNoKeywordOrOtherElement_ShouldNotBeReported(string comment)
		=> await AnalyzerVerifier<KeywordInCommentAnalyzer>.VerifyAsync(
			$"/// <summary>{comment}</summary>\nclass MyClass;");

	[Test]
	[Arguments("<c>none</c>, <c>new</c> or <c>all</c>")]
	[Arguments("<c>new</c>, <c>default</c>,\n/// and <c>all</c>")]
	[Arguments("<c>1</c> and <c>true</c>")]
	[Arguments("<c>false</c>/<c>0</c>")]
	public async Task WhenListedWithOtherValue_ShouldNotBeReported(string comment)
		=> await AnalyzerVerifier<KeywordInCommentAnalyzer>.VerifyAsync(
			$"/// <summary>{comment}</summary>\nclass MyClass;");

	[Test]
	[Arguments("[|<c>in</c>|], [|<c>ref</c>|] or [|<c>out</c>|]")]
	[Arguments("[|<c>in</c>|] or <c>ref readonly</c>")]
	[Arguments("The [|<c>true</c>|] operator (<c>op_True</c>)")]
	[Arguments("[|<c>params</c>|] arrays, <c>dynamic</c>")]
	[Arguments("[|<c>null</c>|] or <see cref=\"MyClass\" />")]
	public async Task WhenNotListedWithOtherValue_ShouldBeReported(string comment)
		=> await AnalyzerVerifier<KeywordInCommentAnalyzer>.VerifyAsync(
			$"/// <summary>{comment}</summary>\nclass MyClass;");

	[Test]
	public async Task WhenOrdinaryComment_ShouldNotBeReported()
		=> await AnalyzerVerifier<KeywordInCommentAnalyzer>.VerifyAsync("// <c>null</c>\nclass MyClass;");

	[Test]
	[Arguments("null")]
	[Arguments("true")]
	[Arguments("static")]
	[Arguments("async")]
	[Arguments("await")]
	public async Task WhenKeyword_ShouldUseLangword(string keyword)
		=> await Fix(
			$"/// <summary>Is [|<c>{keyword}</c>|].</summary>\nclass MyClass;",
			$"/// <summary>Is <see langword=\"{keyword}\" />.</summary>\nclass MyClass;");

	[Test]
	public async Task WhenKeyword_ShouldReportIt()
		=> await AnalyzerVerifier<KeywordInCommentAnalyzer>.VerifyAsync(
			"/// <summary>{|#0:<c>null</c>|}</summary>\nclass MyClass;",
			expected: new DiagnosticResult(DiagnosticDescriptors.KeywordInComment)
				.WithLocation(0)
				.WithArguments("null"));

	[Test]
	public async Task WhenSeveralKeywords_ShouldFixAll()
		=> await Fix(
			"""
			/** <summary>[|<c>true</c>|][|<c>true</c>|]</summary> */
			class MyClass
			{
				/// <param name="x">[|<c>null</c>|], [|<c>null</c>|] or
				///     [|<c>null</c>|]</param>
				/// <returns><para>[|<c>false</c>|]</para></returns>
				bool MyMethod(string x) => false;
			}
			""",
			"""
			/** <summary><see langword="true" /><see langword="true" /></summary> */
			class MyClass
			{
				/// <param name="x"><see langword="null" />, <see langword="null" /> or
				///     <see langword="null" /></param>
				/// <returns><para><see langword="false" /></para></returns>
				bool MyMethod(string x) => false;
			}
			""");

	private static async Task Fix(string source, string fixedSource)
		=> await CodeFixVerifier<KeywordInCommentAnalyzer, KeywordInCommentCodeFixProvider>
			.VerifyAsync(source, fixedSource);
}
