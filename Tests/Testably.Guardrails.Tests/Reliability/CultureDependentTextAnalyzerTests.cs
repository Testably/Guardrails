using System.Linq;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Reliability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Reliability;

public sealed class CultureDependentTextAnalyzerTests
{
	private const string ReportIntegers = "dotnet_diagnostic.GRD5001.report_integers = true";

	[Test]
	public async Task WhenConcatenated_ShouldBeReported()
		=> await Verify(
			"""
			string text = "a" + {|#0:number|} + 'b' + 1 + ({|#1:number + 1|});
			text += {|#2:date|};
			text += "c";
			text = {|#3:number|} + "d";
			double sum = number + 1.5;
			sum += number;
			""",
			Result(0, "double"),
			Result(1, "double"),
			Result(2, "DateTime"),
			Result(3, "double"));

	[Test]
	public async Task WhenConstantIsNotNegative_ShouldNotBeReported()
		=> await VerifyWithIntegers(
			"""
			const int Positive = 1;
			const int Negative = -1;
			_ = $"{Positive}{0L}{Positive:D2}{{|#0:Negative|}}{{|#1:Positive|}:N0}";
			""",
			Result(0, "int"),
			Result(1, "int"));

	[Test]
	[Arguments("sbyte")]
	[Arguments("short")]
	[Arguments("int")]
	[Arguments("long")]
	[Arguments("nint")]
	[Arguments("float")]
	[Arguments("double")]
	[Arguments("decimal")]
	[Arguments("Half")]
	[Arguments("Int128")]
	[Arguments("System.Numerics.BigInteger", "BigInteger")]
	[Arguments("DateTime")]
	[Arguments("DateTimeOffset")]
	[Arguments("DateOnly")]
	[Arguments("TimeOnly")]
	[Arguments("int?")]
	[Arguments("DateOnly?")]
	public async Task WhenInterpolated_ShouldReportTypesThatDependOnTheCulture(string type, string? name = null)
		=> await VerifyWithIntegers(
			$$$"""
			   {{{type}}} value = default({{{type}}});
			   _ = $"a{{|#0:value|}}";
			   """,
			Result(0, name ?? type));

	[Test]
	[Arguments("int", "", true)]
	[Arguments("int", "D3", true)]
	[Arguments("int", "X", false)]
	[Arguments("int", "x8", false)]
	[Arguments("int", "B", false)]
	[Arguments("uint", "D3", false)]
	[Arguments("uint", "G", false)]
	[Arguments("uint", "000", false)]
	[Arguments("uint", "N0", true)]
	[Arguments("uint", "0.0", true)]
	[Arguments("UInt128", "N0", true)]
	[Arguments("UInt128", "D", false)]
	[Arguments("System.Numerics.BigInteger", "X", false)]
	[Arguments("double", "F1", true)]
	[Arguments("DateTime", "yyyy-MM-dd", true)]
	[Arguments("DateTime", "O", false)]
	[Arguments("DateTime", "s", false)]
	[Arguments("DateTimeOffset", "u", false)]
	[Arguments("DateOnly", "o", false)]
	[Arguments("TimeSpan", "G", true)]
	[Arguments("TimeSpan", "c", false)]
	public async Task WhenInterpolatedWithFormat_ShouldConsiderTheFormat(string type, string format, bool isReported)
		=> await VerifyWithIntegers(
			$$$"""
			   {{{type}}} value = default;
			   _ = $"{{|#0:value|},5{{{(format.Length == 0 ? "" : ":" + format)}}}}";
			   """,
			isReported ? [Result(0, type.Split('.')[^1]),] : []);

	[Test]
	[Arguments("")]
	[Arguments("dotnet_diagnostic.GRD5001.report_integers = false")]
	[Arguments("dotnet_diagnostic.GRD5001.report_integers = yes")]
	public async Task WhenIntegersAreNotTurnedOn_ShouldOnlyReportFormatsThatDependOnTheCulture(string editorConfig)
		=> await Verify(
			"""
			sbyte s = -1; short h = -1; int i = -1; int? o = -1; long l = -1; nint n = -1;
			Int128 v = -1; System.Numerics.BigInteger b = -1;
			_ = $"{s}{h}{i}{o}{l}{n}{v}{b}{i:D3}{{|#0:i|}:N0}{{|#1:b|}:N0}{{|#2:number|}}" + i;
			""",
			editorConfig,
			Result(0, "int"),
			Result(1, "BigInteger"),
			Result(2, "double"));

	[Test]
	public async Task WhenNumberOfItems_ShouldNotBeReported()
		=> await VerifyWithIntegers(
			"""
			System.Collections.Generic.List<int> list = [];
			_ = $"{"a".Length}{list.Count}{new int[1].LongLength}{list.Count(x => x > 1)}" + list.Count;
			_ = $"{{|#0:list.Count - 1|}}{{|#1:list.Count|}:N0}";
			""",
			Result(0, "int"),
			Result(1, "int"));

	[Test]
	public async Task WhenOtherTypes_ShouldNotBeReported()
		=> await Verify(
			"""
			byte b = 1; ushort s = 1; uint i = 1; ulong l = 1; nuint n = 1; UInt128 u = 1;
			char c = 'c'; bool flag = true; object obj = 1.5; Guid guid = default; TimeSpan time = default;
			DayOfWeek day = default; Version version = new();
			_ = $"{b}{s}{i}{l}{n}{u}{c}{flag}{obj}{guid}{time}{day}{version}{null}{"text"}{number.ToString(CultureInfo.InvariantCulture)}";
			_ = "" + b + s + i + l + n + u + c + flag + obj + guid + time + day + version + null;
			""");

	[Test]
	public async Task WhenReceiverFormats_ShouldNotBeReported()
		=> await Verify(
			"""
			_ = string.Create(CultureInfo.InvariantCulture, $"{number}");
			_ = string.Create(CultureInfo.InvariantCulture, $"{number}" + $"{date}" + $"{number}");
			_ = FormattableString.Invariant($"{number}");
			IFormattable formattable = $"{number}";
			new System.Text.StringBuilder().Append($"{number}");
			""");

	[Test]
	public async Task WhenUsedAsString_ShouldBeReported()
		=> await Verify(
			"""
			object text = $"{{|#0:number|}}";
			Console.WriteLine($"{$"{{|#1:number|}}"}" + $"{{|#2:date|}}");
			""",
			Result(0, "double"),
			Result(1, "double"),
			Result(2, "DateTime"));

	[Test]
	public async Task WhenUserDefinedOperatorReturnsString_ShouldNotBeReported()
		=> await AnalyzerVerifier<CultureDependentTextAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				public static string operator +(MyClass a, double b) => "";
				public string MyMethod(double number) => this + number;
			}
			""");

	private static async Task VerifyWithIntegers(string statements, params DiagnosticResult[] expected)
		=> await Verify(statements, ReportIntegers, expected);

	private static async Task Verify(string statements, params DiagnosticResult[] expected)
		=> await Verify(statements, null, expected);

	private static async Task Verify(string statements, string? editorConfig, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<CultureDependentTextAnalyzer>.VerifyAsync(
			$$"""
			  using System;
			  using System.Globalization;
			  using System.Linq;

			  public class MyClass
			  {
			  	public void MyMethod(double number, DateTime date)
			  	{
			  		{{statements}}
			  	}
			  }
			  """, editorConfig, expected);

	private static DiagnosticResult Result(int location, string type)
		=> new DiagnosticResult(DiagnosticDescriptors.CultureDependentText)
			.WithLocation(location)
			.WithArguments(type);
}
