using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Reliability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Reliability;

public sealed class CancellationTokenAnalyzerTests
{
	[Test]
	[Arguments("[|Optional|]();", "Optional(cancellationToken: token);")]
	[Arguments("[|Optional|](1);", "Optional(1, token);")]
	[Arguments("[|Optional|](value: 1);", "Optional(value: 1, cancellationToken: token);")]
	[Arguments("[|Middle|]();", "Middle(token);")]
	[Arguments("[|Last|](1);", "Last(1, cancellationToken: token);")]
	[Arguments("[|Overloaded|](1);", "Overloaded(1, token);")]
	[Arguments("[|Generic|](1);", "Generic(1, token);")]
	[Arguments("this.[|Extension|](1);", "this.Extension(1, token);")]
	[Arguments("this.[|GenericExtension|]();", "this.GenericExtension(token);")]
	[Arguments("this.[|GenericExtension|](1);", "this.GenericExtension(1, token);")]
	[Arguments("this.[|GenericExtension<int>|]();", "this.GenericExtension<int>(token);")]
	[Arguments("Extensions.[|Extension|](this, 1);", "Extensions.Extension(this, 1, token);")]
	[Arguments("Task.[|Delay|](1);", "Task.Delay(1, token);")]
	[Arguments("Task.[|Run|](() => { });", "Task.Run(() => { }, token);")]
	[Arguments("new MemoryStream().[|FlushAsync|]();", "new MemoryStream().FlushAsync(token);")]
	[Arguments("new Derived().[|Inherited|]();", "new Derived().Inherited(token);")]
	[Arguments("[|Middle|](); [|Middle|](); [|Middle|]();", "Middle(token); Middle(token); Middle(token);")]
	[Arguments("Task.[|Run|](() => Task.[|Delay|](1));", "Task.Run(() => Task.Delay(1, token), token);")]
	public async Task WhenNotPassed_ShouldAddIt(string statement, string expected)
		=> await Fix(
			Source("void MyMethod(CancellationToken token) { " + statement + " }"),
			Source("void MyMethod(CancellationToken token) { " + expected + " }"));

	[Test]
	[Arguments("void MyMethod(Context context) => [|Optional|]();", "context.CancellationToken")]
	[Arguments("void MyMethod(CancellationTokenSource source) => [|Optional|]();", "source.Token")]
	[Arguments("void MyMethod(Context @event) => [|Optional|]();", "@event.CancellationToken")]
	[Arguments("void MyMethod(Context context, CancellationToken token) => [|Optional|]();", "token")]
	[Arguments("void MyMethod() { CancellationToken token = Token; [|Optional|](); }", "token")]
	[Arguments("void MyMethod(CancellationToken outer) { Action<CancellationToken> x = inner => [|Optional|](); }",
		"inner")]
	[Arguments("void MyMethod(CancellationToken token) { Action x = () => [|Optional|](); }", "token")]
	[Arguments("void MyMethod() => [|Optional|]();", "Token")]
	[Arguments("CancellationToken Init { get; init; } void MyMethod() => [|Optional|]();", "Init")]
	[Arguments("void MyMethod() { Action x = () => [|Optional|](); }", "Token")]
	[Arguments("static void MyMethod() => [|Optional|]();", "StaticToken")]
	[Arguments("void MyMethod(CancellationToken token) { Action x = static () => [|Optional|](); }", "StaticToken")]
	[Arguments("void MyMethod(CancellationToken token) { F(); static void F() => [|Optional|](); }", "StaticToken")]
	[Arguments("void MyMethod() { [|Optional|](); CancellationToken later = default; }", "Token")]
	[Arguments("void MyMethod() { CancellationToken own = Create([|Optional|]()); }", "Token")]
	[Arguments("void MyMethod() { CancellationToken none = CancellationToken.None; [|Optional|](); }", "Token")]
	[Arguments("void MyMethod() { CancellationToken none = default; [|Optional|](); }", "Token")]
	[Arguments("void MyMethod() { CancellationToken none = default(CancellationToken); [|Optional|](); }", "Token")]
	[Arguments("void MyMethod() { CancellationToken none; [|Optional|](); }", "Token")]
	[Arguments("void MyMethod(out CancellationToken token) { token = default; [|Optional|](); }", "Token")]
	public async Task WhenTokenIsAvailable_ShouldUseTheClosest(string member, string token)
	{
		const string members = """
		                       CancellationToken Token => default;
		                       static readonly CancellationToken StaticToken;
		                       static CancellationToken Create(int value) => default;
		                       """;
		await Fix(Source(member + members), Source(member.Replace("[|Optional|]()", $"Optional(cancellationToken: {token})") + members));
	}

	[Test]
	public async Task WhenTokenIsParameterOfPrimaryConstructor_ShouldOnlyUseItInInstanceMembers()
		=> await Fix(
			"""
			using System.Threading;
			class A(CancellationToken token)
			{
				int _field = [|Get|]();
				static int _static = Get();
				int Instance() => [|Get|]();
				static int Static() => Get();
				static int Get(CancellationToken cancellationToken = default) => 1;
			}
			""",
			"""
			using System.Threading;
			class A(CancellationToken token)
			{
				int _field = Get(token);
				static int _static = Get();
				int Instance() => Get(token);
				static int Static() => Get();
				static int Get(CancellationToken cancellationToken = default) => 1;
			}
			""");

	[Test]
	public async Task WhenTokenIsMemberOfParameterOfPrimaryConstructor_ShouldNotBeReported()
		=> await AnalyzerVerifier<CancellationTokenAnalyzer>.VerifyAsync(
			"""
			using System.Threading;
			class Service { public CancellationToken Closing { get; } }
			class A(Service service)
			{
				Service Service { get; } = service;
				int Instance() => service is null ? 0 : Get();
				static int Get(CancellationToken cancellationToken = default) => 1;
			}
			""");

	[Test]
	public async Task WhenNotPassed_ShouldReportTheToken()
		=> await AnalyzerVerifier<CancellationTokenAnalyzer>.VerifyAsync(
			Source("void MyMethod(CancellationToken token) => {|#0:Optional|}();"),
			expected: new DiagnosticResult(DiagnosticDescriptors.CancellationTokenNotPassed)
				.WithLocation(0)
				.WithArguments("token", "Optional"));

	[Test]
	[Arguments("Optional(1, token);")]
	[Arguments("Optional(1, CancellationToken.None);")]
	[Arguments("Optional(cancellationToken: default);")]
	[Arguments("Overloaded(1, token);")]
	[Arguments("OtherReturnType(1);")]
	[Arguments("OtherParameter(1);")]
	[Arguments("OtherReference(1);")]
	[Arguments("OtherArity(1);")]
	[Arguments("ObsoleteOverload();")]
	[Arguments("new Other().PrivateOverload();")]
	[Arguments("WithParams(1, 2, 3);")]
	[Arguments("WithSource(new CancellationTokenSource());")]
	[Arguments("CancellationTokenSource.CreateLinkedTokenSource(token);")]
	[Arguments("Expression<Action> x = () => Overloaded(1);")]
	public async Task WhenPassedOrNotPossible_ShouldNotBeReported(string statement)
		=> await AnalyzerVerifier<CancellationTokenAnalyzer>.VerifyAsync(
			Source("void MyMethod(CancellationToken token) { " + statement + " }"));

	[Test]
	[Arguments("void MyMethod() => Optional();")]
	[Arguments("CancellationToken Token => default; static void MyMethod() => Optional();")]
	[Arguments("CancellationToken Token => default; int _field = Optional();")]
	[Arguments("CancellationToken _token; void MyMethod() => Optional();")]
	[Arguments("CancellationToken Token { get; set; } void MyMethod() => Optional();")]
	[Arguments("public CancellationToken Token { get; private set; } void MyMethod() => Optional();")]
	[Arguments("void MyMethod() { CancellationToken received = CancellationToken.None; Source(); "
	           + "void Source(CancellationToken token = default) => received = token; }")]
	[Arguments("void Own() { } void Own(CancellationToken token) { Own(); }")]
	public async Task WhenNoTokenIsAvailable_ShouldNotBeReported(string members)
		=> await AnalyzerVerifier<CancellationTokenAnalyzer>.VerifyAsync(Source(members));

	private static async Task Fix(string source, string fixedSource)
		=> await CodeFixVerifier<CancellationTokenAnalyzer, CancellationTokenCodeFixProvider>
			.VerifyAsync(source, fixedSource);

	private static string Source(string members)
		=> $$"""
		     using System;
		     using System.IO;
		     using System.Linq.Expressions;
		     using System.Threading;
		     using System.Threading.Tasks;

		     class MyClass
		     {
		     	{{members}}

		     	static int Optional(int value = 0, CancellationToken cancellationToken = default) => 1;
		     	static void Middle(CancellationToken cancellationToken = default, int value = 0) { }
		     	static void Last(int value, int other = 0, CancellationToken cancellationToken = default) { }
		     	static void Overloaded(int value) { }
		     	static void Overloaded(int value, CancellationToken cancellationToken) { }
		     	static void Generic<T>(T value) { }
		     	static void Generic<T>(T value, CancellationToken cancellationToken) { }
		     	static void OtherReturnType(int value) { }
		     	static int OtherReturnType(int value, CancellationToken cancellationToken) => 1;
		     	static void OtherParameter(int value) { }
		     	static void OtherParameter(string value, CancellationToken cancellationToken) { }
		     	static void OtherReference(int value) { }
		     	static void OtherReference(ref int value, CancellationToken cancellationToken) { }
		     	static void OtherArity(int value) { }
		     	static void OtherArity<T>(int value, CancellationToken cancellationToken) { }
		     	static void ObsoleteOverload() { }
		     	[Obsolete] static void ObsoleteOverload(CancellationToken cancellationToken) { }
		     	static void WithSource(CancellationTokenSource source, CancellationToken cancellationToken = default) { }
		     	static void WithParams(int value, params int[] others) { }
		     	static void WithParams(int value, int[] others, CancellationToken cancellationToken) { }
		     }

		     class Context { public CancellationToken CancellationToken { get; } }
		     class Other { public void PrivateOverload() { } private void PrivateOverload(CancellationToken token) { } }
		     class Base { public void Inherited(CancellationToken token) { } }
		     class Derived : Base { public void Inherited() { } }

		     static class Extensions
		     {
		     	public static void Extension(this MyClass @this, int value) { }
		     	public static void Extension(this MyClass @this, int value, CancellationToken cancellationToken) { }
		     	public static void GenericExtension<T>(this T value) { }
		     	public static void GenericExtension<T>(this T value, CancellationToken cancellationToken) { }
		     	public static void GenericExtension<T1, T2>(this T1 value, T2 other) { }
		     	public static void GenericExtension<T1, T2>(this T1 value, T2 other, CancellationToken cancellationToken) { }
		     	public static void GenericExtension<T>(this MyClass value) { }
		     	public static void GenericExtension<T>(this MyClass value, CancellationToken cancellationToken) { }
		     }
		     """;
}
