using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class MemberOrderAnalyzerTests
{
	[Test]
	[Arguments("const int A = 1; public enum {|#0:B|} { }")]
	[Arguments("static int A; const int {|#0:B|} = 1;")]
	[Arguments("readonly int A; static readonly int {|#0:B|};")]
	[Arguments("int A; readonly int {|#0:B|};")]
	[Arguments("event Action A; int {|#0:B|};")]
	[Arguments("event Action A; {|#0:MyType|}() { }", "MyType")]
	[Arguments("int A => 1; event Action {|#0:B|};")]
	[Arguments("int A => 1; event Action {|#0:B|} { add { } remove { } }")]
	[Arguments("int A => 1; delegate void {|#0:B|}();")]
	[Arguments("void A() { } int {|#0:B|} => 1;")]
	[Arguments("void A() { } int {|#0:this|}[int index] => 1;", "this")]
	[Arguments("class A { } public static MyType operator {|#0:+|}(MyType value) => value;", "+")]
	[Arguments("class A { } public static {|#0:implicit|} operator int(MyType value) => 1;", "implicit")]
	[Arguments("class A { } void {|#0:Dispose|}() { }", "Dispose")]
	[Arguments("class A { } ~{|#0:MyType|}() { }", "MyType")]
	[Arguments("enum A { } void {|#0:B|}() { }")]
	[Arguments("int C => 1; void A() { } void D() { } int {|#0:B|} => 1; int E;")]
	public async Task WhenMemberIsOutOfOrder_ShouldBeReported(string members, string name = "B")
		=> await Verify(members, null, new DiagnosticResult(DiagnosticDescriptors.MemberOutOfOrder)
			.WithLocation(0)
			.WithArguments(name, "A"));

	[Test]
	[Arguments("public enum A { } const int B = 1; static int C; readonly int D; int E; MyType() { } event Action F;")]
	[Arguments("delegate void A(); event Action B; int C => 1; int this[int index] => 1; void D() { }")]
	[Arguments("void A() { } void Dispose() { } ~MyType() { } class B { } enum C { } struct D { } interface E { }")]
	[Arguments("int A => 1; int _b; int B => _b; void C() { }")]
	[Arguments("int A;")]
	public async Task WhenMembersAreInOrder_ShouldNotBeReported(string members)
		=> await Verify(members);

	[Test]
	public async Task WhenLayoutIsFixed_ShouldNotBeReported()
		=> await AnalyzerVerifier<MemberOrderAnalyzer>.VerifyAsync(
			"""
			using System.Runtime.InteropServices;

			[StructLayout(LayoutKind.Sequential)]
			struct MyStruct { int A; readonly int B; }
			""");

	[Test]
	[Arguments("int A => 1; int {|#0:B|};", "field, property")]
	[Arguments("int A => 1; class C { } int {|#0:B|};", "field, property")]
	public async Task WhenOrderIsConfigured_ShouldReportTheOthers(string members, string order)
		=> await Verify(members, $"dotnet_diagnostic.GRD4013.member_order = {order}",
			new DiagnosticResult(DiagnosticDescriptors.MemberOutOfOrder)
				.WithLocation(0)
				.WithArguments("B", "A"));

	[Test]
	[Arguments("int A; int B => 1;", "property, field", "B")]
	public async Task WhenOrderIsConfigured_ShouldReplaceTheDefault(string members, string order, string name)
		=> await Verify(members.Replace("B", "{|#0:B|}"), $"dotnet_diagnostic.GRD4013.member_order = {order}",
			new DiagnosticResult(DiagnosticDescriptors.MemberOutOfOrder)
				.WithLocation(0)
				.WithArguments(name, "A"));

	[Test]
	[Arguments("class A { } int B; void C() { }", "field, method")]
	[Arguments("int B; class A { } void C() { }", "field, method")]
	public async Task WhenKindIsNotConfigured_ShouldNotBeReported(string members, string order)
		=> await Verify(members, $"dotnet_diagnostic.GRD4013.member_order = {order}");

	private static async Task Verify(string members, string? editorConfig = null, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<MemberOrderAnalyzer>.VerifyAsync(
			$$"""
			  using System;

			  class MyType
			  {
			  	{{members}}
			  }
			  """, editorConfig, expected);
}
