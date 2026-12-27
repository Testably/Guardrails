using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Design;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Design;

public sealed class TooManyParametersAnalyzerTests
{
	private const string AllowOneParameter = "dotnet_diagnostic.GRD2001.max_parameters = 1";

	[Test]
	public async Task WhenCountExceedsTheDefault_ShouldBeReported()
		=> await AnalyzerVerifier<TooManyParametersAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				public void Allowed(int a, int b, int c, int d, int e, int f, int g) { }
				public void {|#0:TooMany|}(int a, int b, int c, int d, int e, int f, int g, int h) { }
			}
			""",
			expected: Result(0, "MyClass.TooMany(int, int, int, int, int, int, int, int)", 8, 7));

	[Test]
	public async Task WhenDeclaredOnMethodsOrConstructors_ShouldBeReported()
		=> await AnalyzerVerifier<TooManyParametersAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				public {|#0:MyClass|}(int a, int b) { }
				public static void {|#1:Static|}(int a, int b) { }
			}

			public class {|#2:Primary|}(int a, int b)
			{
				public int Sum => a + b;
			}

			public partial class MyPartial
			{
				partial void {|#3:Method|}(int a, int b);
				partial void Method(int a, int b) { }
			}

			public interface IMyInterface
			{
				void {|#4:Method|}(int a, int b);
			}
			""", AllowOneParameter, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyClass.MyClass(int, int)", 2, 1),
			Result(1, "MyClass.Static(int, int)", 2, 1),
			Result(2, "Primary.Primary(int, int)", 2, 1),
			Result(3, "MyPartial.Method(int, int)", 2, 1),
			Result(4, "IMyInterface.Method(int, int)", 2, 1));

	[Test]
	public async Task WhenOtherMembers_ShouldNotBeReported()
		=> await AnalyzerVerifier<TooManyParametersAnalyzer>.VerifyAsync(
			"""
			public delegate void MyDelegate(int a, int b);

			public class MyClass
			{
				public int this[int a, int b] => a + b;
				public static MyClass operator +(MyClass a, MyClass b) => a;
			}
			""", AllowOneParameter);

	[Test]
	public async Task WhenSignatureIsPredetermined_ShouldNotBeReported()
		=> await AnalyzerVerifier<TooManyParametersAnalyzer>.VerifyAsync(
			"""
			using System.Collections.Generic;
			using System.Runtime.InteropServices;

			public class MyComparer : Comparer<int>, IEqualityComparer<string>, IComparer<string>
			{
				public override int Compare(int a, int b) => 0;
				public bool Equals(string a, string b) => true;
				public int GetHashCode(string a) => 0;
				int IComparer<string>.Compare(string a, string b) => 0;

				[DllImport("native")]
				private static extern void Native(int a, int b);
			}
			""", AllowOneParameter);

	private static DiagnosticResult Result(int location, string member, int count, int maximum)
		=> new DiagnosticResult(DiagnosticDescriptors.TooManyParameters)
			.WithLocation(location)
			.WithArguments(member, count, maximum);
}
