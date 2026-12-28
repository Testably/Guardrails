using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Complexity;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Complexity;

public sealed class CognitiveComplexityAnalyzerTests
{
	private const string ReportEverything = "dotnet_diagnostic.GRD1001.max_cognitive_complexity = 0";

	[Test]
	[Arguments("if (a) { }", 1)]
	[Arguments("if (a) { } else { }", 2)]
	[Arguments("if (a) { } else if (b) { } else { }", 3)]
	[Arguments("if (a) { } else if (b) { if (c) { } }", 4)]
	[Arguments("if (a) { } else { if (b) { } }", 4)]
	[Arguments("if (a) { if (b) { if (c) { } } }", 6)]
	[Arguments("for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) { } }", 3)]
	[Arguments("foreach (int x in new int[0]) { while (a) { } }", 3)]
	[Arguments("foreach (var (x, y) in new (int, int)[0]) { do { } while (a); }", 3)]
	[Arguments("switch (n) { case 1: break; case 2: break; default: break; }", 1)]
	[Arguments("switch (n) { case 1: if (a) { } break; }", 3)]
	[Arguments("_ = n switch { 1 => 1, 2 => 2, 3 => 3, _ => 4 };", 1)]
	[Arguments("_ = n switch { 1 => a ? 1 : 2, _ => 4 };", 3)]
	[Arguments("try { } catch (System.Exception) when (a) { if (b) { } } finally { }", 3)]
	[Arguments("try { } catch (System.Exception) when (a && b) { }", 2)]
	[Arguments("for (int i = 0; i < n; i = a ? 1 : 2) { }", 2)]
	[Arguments("try { if (a) { } } finally { if (b) { } }", 2)]
	[Arguments("_ = a ? b ? 1 : 2 : 3;", 3)]
	[Arguments("System.Action f = () => { if (a) { } };", 2)]
	[Arguments("System.Action<int> f = x => { if (a) { } };", 2)]
	[Arguments("System.Action f = delegate { if (a) { } };", 2)]
	[Arguments("void Local() { if (a) { } }", 2)]
	[Arguments("bool Local() => a && b;", 1)]
	public async Task ControlFlow_ShouldIncreaseComplexity(string statement, int complexity)
		=> await VerifyStatement(statement, complexity);

	[Test]
	[Arguments("_ = a && b && c && d;", 1)]
	[Arguments("_ = a || b || c || d;", 1)]
	[Arguments("_ = a && b || c;", 2)]
	[Arguments("_ = a && b || c && d;", 3)]
	[Arguments("_ = a && (b && c) && d;", 1)]
	[Arguments("_ = a && (b || c) && d;", 2)]
	[Arguments("_ = a && !(b && c);", 2)]
	public async Task LogicalOperators_ShouldCountOncePerSequence(string statement, int complexity)
		=> await VerifyStatement(statement, complexity);

	[Test]
	public async Task WhenAllowedForFieldEventOrInterface_ShouldNotBeReported()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			using Testably.Guardrails;

			public class MyClass
			{
				[AllowComplexity]
				private System.Func<bool, int> _field = a => a ? 1 : 2;

				[AllowComplexity]
				public event System.Action MyEvent { add { if (value != null) { } } remove { } }
			}

			[AllowComplexity]
			public interface IMyInterface
			{
				void MyMethod(bool a) { if (a) { } }
			}
			""", ReportEverything);

	[Test]
	public async Task WhenAllowedForMember_ShouldOverrideTheType()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			using Testably.Guardrails;

			[AllowComplexity]
			public class MyClass
			{
				public void Allowed(bool a) { if (a) { if (a) { } } }

				[AllowComplexity(Max = 2, Reason = "test")]
				public void {|#0:NotAllowed|}(bool a) { if (a) { if (a) { } } }

				public class Nested
				{
					public void Allowed(bool a) { if (a) { if (a) { } } }
				}
			}
			""", ReportEverything,
			expected: Result(0, "MyClass.NotAllowed(bool)", 3, 2));

	[Test]
	public async Task WhenAllowedUpToAMaximum_ShouldOnlyReportHigherComplexity()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			using Testably.Guardrails;

			[AllowComplexity(Max = 1)]
			public struct MyStruct
			{
				public MyStruct(bool a) { if (a) { } }
				public void {|#0:TooComplex|}(bool a) { if (a) { if (a) { } } }
				[AllowComplexity(Max = 3)]
				public bool Property { get { if (true) { if (true) { } } return true; } }
			}
			""", ReportEverything,
			expected: Result(0, "MyStruct.TooComplex(bool)", 3, 1));

	[Test]
	public async Task WhenComplexityEqualsTheDefault_ShouldNotBeReported()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				public void Allowed(bool a)
				{
					if (a) { if (a) { if (a) { if (a) { if (a) { } } } } }
				}

				public void {|#0:TooComplex|}(bool a)
				{
					if (a) { if (a) { if (a) { if (a) { if (a) { } } } } }
					if (a) { }
				}
			}
			""",
			expected: Result(0, "MyClass.TooComplex(bool)", 16, 15));

	[Test]
	public async Task WhenChainIsTooLongToAnalyze_ShouldSkipTheMember()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			$$"""
			  public class MyClass
			  {
			  	public void Skipped(string s) { _ = ""{{string.Concat(Enumerable.Repeat(" + s", 5000))}}; }
			  	public void {|#0:Analyzed|}(bool a) { if (a) { } }
			  }
			  """, ReportEverything,
			expected: Result(0, "MyClass.Analyzed(bool)", 1, 0));

	[Test]
	[Arguments("-1")]
	[Arguments("many")]
	public async Task WhenConfiguredMaximumIsInvalid_ShouldUseTheDefault(string maximum)
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"public class MyClass { public void MyMethod(bool a) { if (a) { } } }",
			"dotnet_diagnostic.GRD1001.max_cognitive_complexity = " + maximum);

	[Test]
	public async Task WhenElseIfChainIsVeryLong_ShouldBeReported()
		=> await VerifyStatement(
			"if (a) { }" + string.Concat(Enumerable.Repeat(" else if (a) { }", 1000)), 1001);

	[Test]
	[Arguments("// <auto-generated/>", false)]
	[Arguments("", true)]
	public async Task WhenGenerated_ShouldNotBeReported(string header, bool isReported)
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			header + "\npublic class MyClass { public void {|#0:MyMethod|}(bool a) { if (a) { } } }",
			ReportEverything,
			expected: isReported ? [Result(0, "MyClass.MyMethod(bool)", 1, 0),] : []);

	[Test]
	public async Task WhenInBaseArgumentsOfPrimaryConstructor_ShouldBeReported()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			public class Base(int value) { public int Value => value; }

			[System.Obsolete("")]
			public class {|#0:MyClass|}(bool a) : Base(a ? 1 : 2)
			{
				public void {|#1:MyMethod|}(bool b) { if (b) { } }
			}
			""", ReportEverything, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyClass.MyClass(bool)", 1, 0),
			Result(1, "MyClass.MyMethod(bool)", 1, 0));

	[Test]
	public async Task WhenInOtherMembers_ShouldBeReportedAtTheirName()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				private static bool a;
				private System.Action {|#0:_field|} = () => { if (a) { } };
				public {|#1:MyClass|}() { if (a) { } }
				public int {|#2:Expression|} => a ? 1 : 2;
				public int {|#3:Accessor|} { get { return a ? 1 : 2; } set { } }
				public static MyClass operator {|#4:+|}(MyClass x, MyClass y) => a ? x : y;
			}
			""", ReportEverything, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyClass._field", 2, 0),
			Result(1, "MyClass.MyClass()", 1, 0),
			Result(2, "MyClass.Expression.get", 1, 0),
			Result(3, "MyClass.Accessor.get", 1, 0),
			Result(4, "MyClass.operator +(MyClass, MyClass)", 1, 0));

	[Test]
	[Arguments("")]
	[Arguments("[assembly: System.Reflection.AssemblyTitle(\"test\")]")]
	public async Task WhenInTopLevelStatements_ShouldNotIncludeTheTypes(string attribute)
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			attribute + """

			{|#0:if (args.Length > 0) { }|}

			public class MyClass
			{
				public void {|#1:MyMethod|}(bool a) { if (a) { if (a) { } } }
			}
			""", ReportEverything, OutputKind.ConsoleApplication,
			Result(0, "<top-level-statements-entry-point>", 1, 0),
			Result(1, "MyClass.MyMethod(bool)", 3, 0));

	[Test]
	public async Task WhenInTypeOfFileWithAssemblyAttribute_ShouldOnlyBeReportedForTheMember()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			[assembly: System.Reflection.AssemblyTitle("test")]

			public union MyUnion(int, string)
			{
				public static void {|#0:MyMethod|}(bool a) { if (a) { } }
			}

			public enum MyEnum { {|#1:Value|} = true ? 1 : 2, }

			namespace System.Runtime.CompilerServices
			{
				public class UnionAttribute : Attribute { }
				public interface IUnion { object Value { get; } }
			}
			""", ReportEverything, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyUnion.MyMethod(bool)", 1, 0),
			Result(1, "MyEnum.Value", 1, 0));

	[Test]
	public async Task WhenPartialTypeIsInSeveralFiles_ShouldReportInTheFileOfTheMember()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			[
				("A.cs", "public partial class MyClass { public partial void MyMethod(bool a); }"),
				("B.cs",
					"public partial class MyClass { public partial void {|#0:MyMethod|}(bool a) { if (a) { } } }"),
			], ReportEverything,
			expected: Result(0, "MyClass.MyMethod(bool)", 1, 0));

	[Test]
	public async Task WhenPropertyHasAttributeOrInitializer_ShouldCountEachPartOnce()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			using Testably.Guardrails;

			public class MyClass
			{
				private static bool a;

				[AllowComplexity(Max = 1)]
				public int Allowed { get { return a ? 1 : 2; } set { if (a) { } } }

				[System.Obsolete("")]
				public int {|#0:Expression|} => a ? 1 : 2;

				[System.Obsolete("")]
				public int {|#1:this|}[int index] { get { return a ? 1 : 2; } }

				public int {|#2:Initializer|} { get; set; } = a ? 1 : 2;

				[System.Obsolete("")]
				public event System.Action {|#3:MyEvent|} { add { if (a) { } } remove { } }
			}
			""", ReportEverything, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyClass.Expression.get", 1, 0),
			Result(1, "MyClass.this[int].get", 1, 0),
			Result(2, "MyClass.Initializer", 1, 0),
			Result(3, "MyClass.MyEvent.add", 1, 0));

	[Test]
	public async Task WhenRecursive_ShouldCountOnce()
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				private MyClass _child;
				public void {|#0:Direct|}() { Direct(); this.Direct(); }
				public void {|#1:OtherInstance|}() { _child?.OtherInstance(); }
				public void {|#2:Generic|}<T>() { Generic<int>(); }
				public void Overload(int value) { Overload(""); }
				public void Overload(string value) { }
			}

			public partial class MyPartial
			{
				public partial void Method();
				public partial void {|#4:Method|}() { Method(); }
			}

			public static class Extensions
			{
				public static void {|#3:Extension|}(this string value) { value.Extension(); }
			}
			""", ReportEverything, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyClass.Direct()", 1, 0),
			Result(1, "MyClass.OtherInstance()", 1, 0),
			Result(2, "MyClass.Generic<T>()", 1, 0),
			Result(3, "Extensions.Extension(string)", 1, 0),
			Result(4, "MyPartial.Method()", 1, 0));

	private static async Task VerifyStatement(string statement, int complexity)
		=> await AnalyzerVerifier<CognitiveComplexityAnalyzer>.VerifyAsync(
			$$"""
			  public class MyClass
			  {
			  	public void {|#0:MyMethod|}(bool a, bool b, bool c, bool d, int n)
			  	{
			  		{{statement}}
			  	}
			  }
			  """, ReportEverything,
			expected: Result(0, "MyClass.MyMethod(bool, bool, bool, bool, int)", complexity, 0));

	private static DiagnosticResult Result(int location, string member, int complexity, int maximum)
		=> new DiagnosticResult(DiagnosticDescriptors.CognitiveComplexity)
			.WithLocation(location)
			.WithArguments(member, complexity, maximum);
}
