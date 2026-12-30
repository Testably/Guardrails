using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class NullForgivingWithoutReasonAnalyzerTests
{
	[Test]
	[Arguments("_ = text{|GRD4010:!|}.Length;")]
	[Arguments("_ = text{|GRD4010:!|}.Trim()!.Length;")]
	[Arguments("string other = null{|GRD4010:!|};")]
	[Arguments("//\n_ = text{|GRD4010:!|}.Length;")]
	[Arguments("if (text{|GRD4010:!|}.Length > 1)\n{\n// Another reason\n}")]
	[Arguments("Action act = () => { _ = text{|GRD4010:!|}.Length; _ = text{|GRD4010:!|}.Length; };")]
	[Arguments("// The outer reason\nAction act = () =>\n{\n_ = text{|GRD4010:!|}.Length;\n};")]
	public async Task WhenReasonIsMissing_ShouldReportTheFirstOfTheStatement(string statement)
		=> await Verify($"void MyMethod(string? text)\n{{\n{statement}\n}}");

	[Test]
	[Arguments("// The reason\n_ = text!.Length;")]
	[Arguments("/* The reason */ _ = text!.Length;")]
	[Arguments("_ = text!.Length; // The reason")]
	[Arguments("_ = text! // The reason\n.Length;")]
	[Arguments("_ = 1 +\n// The reason\ntext!.Length;")]
	[Arguments("_ = text is not null && !(text.Length > 1);")]
	public async Task WhenReasonExists_ShouldNotBeReported(string statement)
		=> await Verify($"void MyMethod(string? text)\n{{\n{statement}\n}}");

	[Test]
	[Arguments("string _text = null{|GRD4010:!|};")]
	[Arguments("/// <summary>The text</summary>\nstring _text = null{|GRD4010:!|};")]
	[Arguments("string Text { get; } = null{|GRD4010:!|};")]
	[Arguments("int Length(string? text) => text{|GRD4010:!|}.Length;")]
	[Arguments("// Set by the framework\nstring _text = null!;")]
	[Arguments("string _text = null!; // Set by the framework")]
	public async Task WhenUsedInMember_ShouldNeedAReason(string member)
		=> await Verify(member);

	private static async Task Verify(string member)
		=> await AnalyzerVerifier<NullForgivingWithoutReasonAnalyzer>.VerifyAsync(
			$"#nullable enable\nusing System;\n\nclass MyClass\n{{\n{member}\n}}");
}
