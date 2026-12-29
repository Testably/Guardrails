using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class UnnamedLiteralAnalyzerTests
{
	[Test]
	[Arguments("Method(1, [|true|]);", "Method(1, flag: true);")]
	[Arguments("Method(1, [|false|], [|null|]);", "Method(1, flag: false, text: null);")]
	[Arguments("Keyword(1, [|null|]);", "Keyword(1, @class: null);")]
	[Arguments("Keyword(1, [|null!|]);", "Keyword(1, @class: null!);")]
	[Arguments("Method(1,\n\t\t// comment\n\t\t[|true|]);", "Method(1,\n\t\t// comment\n\t\tflag: true);")]
	[Arguments("Method([|null|], 1);", "Method(value: null, 1);")]
	[Arguments("new MyClass(1, [|true|]);", "new MyClass(1, flag: true);")]
	[Arguments("MyClass x = new(1, [|true|]);", "MyClass x = new(1, flag: true);")]
	[Arguments("1.Extension([|null|], [|true|]);", "1.Extension(text: null, flag: true);")]
	[Arguments("Nullable(1, [|true|]);", "Nullable(1, flag: true);")]
	[Arguments("Several(1, [|false|], [|false|], [|false|]);", "Several(1, first: false, second: false, third: false);")]
	public async Task WhenUnnamed_ShouldAddTheName(string statement, string expected)
		=> await CodeFixVerifier<UnnamedLiteralAnalyzer, UnnamedLiteralCodeFixProvider>
			.VerifyAsync(Source(statement), Source(expected));

	[Test]
	public async Task WhenUnnamed_ShouldReportTheName()
		=> await AnalyzerVerifier<UnnamedLiteralAnalyzer>.VerifyAsync(Source("Method(1, {|#0:true|});"),
			expected: new DiagnosticResult(DiagnosticDescriptors.UnnamedLiteral)
				.WithLocation(0)
				.WithArguments("flag", "true"));

	[Test]
	public async Task WhenUnnamedInConstructorInitializer_ShouldBeReported()
		=> await CodeFixVerifier<UnnamedLiteralAnalyzer, UnnamedLiteralCodeFixProvider>.VerifyAsync(
			"""
			class Base(int value, bool flag);
			class A() : Base(1, [|true|]);
			class B : Base { B() : base(1, [|false|]) { } }
			""",
			"""
			class Base(int value, bool flag);
			class A() : Base(1, flag: true);
			class B : Base { B() : base(1, flag: false) { } }
			""");

	[Test]
	[Arguments("Method(1, flag: true);")]
	[Arguments("Method(true);")]
	[Arguments("1.Extension(null);")]
	[Arguments("bool flag = true; Method(1, flag);")]
	[Arguments("Method(1, default(bool));")]
	[Arguments("Params(1, true, false);")]
	[Arguments("new Dictionary<int, bool>().Add(1, true);")]
	[Arguments("ReferenceEquals(new object(), null);")]
	[Arguments("string.Equals(\"\", null);")]
	[Arguments("dynamic x = 1; x.Method(1, true);")]
	[Arguments("Expression<Action> x = () => Method(1, true);")]
	public async Task WhenClearOrNotPossible_ShouldNotBeReported(string statement)
		=> await AnalyzerVerifier<UnnamedLiteralAnalyzer>.VerifyAsync(Source(statement));

	private static string Source(string statement)
		=> $$"""
		     #nullable enable
		     using System;
		     using System.Collections.Generic;
		     using System.Linq.Expressions;

		     class MyClass
		     {
		     	public MyClass(int value, bool flag) { }
		     	static void Method(bool flag) { }
		     	static void Method(int value, bool flag) { }
		     	static void Method(int value, bool flag, string? text) { }
		     	static void Keyword(int value, string? @class) { }
		     	static void Method(string? value, int count) { }
		     	static void Nullable(int value, bool? flag) { }
		     	static void Params(int value, params bool[] flags) { }
		     	static void Several(int value, bool first, bool second, bool third) { }
		     	static void MyMethod()
		     	{
		     		{{statement}}
		     	}
		     }

		     static class Extensions
		     {
		     	public static void Extension(this int value, string? text) { }
		     	public static void Extension(this int value, string? text, bool flag) { }
		     }
		     """;
}
