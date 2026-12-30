using System.Linq;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class LineLengthAnalyzerTests
{
	private const string MaximumOf40 = "dotnet_diagnostic.GRD4012.max_line_length = 40";

	[Test]
	[Arguments("class MyClass { int _first; int _second;{|#0: }|}", 42)]
	[Arguments("// A comment with several words that is {|#0:too long|}", 48)]
	[Arguments("class MyClass { string _text = \"a b c d {|#0:e f\"; }|}", 47)]
	[Arguments("/*\nA long comment over two lines with sever{|#0:al words */|}", 51)]
	public async Task WhenLineIsTooLong_ShouldBeReported(string source, int length)
		=> await Verify(source, MaximumOf40, length);

	[Test]
	[Arguments("class MyClass { int _first; int _sec; }")]
	[Arguments("// https://example.com/a/path/that/is/too/long")]
	[Arguments("class MyClassWithANameThatIsFarTooLongForOneLine { }")]
	[Arguments("#pragma warning disable CS0001, CS0002, CS0003")]
	[Arguments("class MyClass { string _text = @\"\na long text with many words in one line\"; }")]
	[Arguments("class MyClass { string _text = $@\"\na long text with many words {1 + 2} in it\"; }")]
	public async Task WhenLineIsShortOrCannotBeWrapped_ShouldNotBeReported(string source)
		=> await AnalyzerVerifier<LineLengthAnalyzer>.VerifyAsync(source, MaximumOf40);

	[Test]
	[Arguments("", "\tclass MyClass { int _first; int _sec{|#0:ond; }|}", 46)]
	[Arguments("tab_width = 2", "\tclass MyClass { int _first; int _secon{|#0:d; }|}", 44)]
	public async Task WhenLineIsIndentedWithTabs_ShouldUseTheTabWidth(string editorConfig, string source, int length)
		=> await Verify(source, $"{MaximumOf40}\n{editorConfig}", length);

	[Test]
	public async Task WhenIndentationIsLongerThanTheMaximum_ShouldNotBeReported()
		=> await AnalyzerVerifier<LineLengthAnalyzer>.VerifyAsync("\t\tclass MyClass { }",
			"dotnet_diagnostic.GRD4012.max_line_length = 5");

	[Test]
	public async Task WhenMaximumIsNotConfigured_ShouldUse120()
		=> await Verify($"// {string.Concat(Enumerable.Repeat("word ", 23))}a {{|#0:b|}}", null, 121, 120);

	private static async Task Verify(string source, string? editorConfig, int length, int maximum = 40)
		=> await AnalyzerVerifier<LineLengthAnalyzer>.VerifyAsync(source, editorConfig,
			new DiagnosticResult(DiagnosticDescriptors.LineTooLong)
				.WithLocation(0)
				.WithArguments(length, maximum));
}
