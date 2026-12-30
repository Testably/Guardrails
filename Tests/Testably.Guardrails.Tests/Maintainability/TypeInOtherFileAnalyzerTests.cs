using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Maintainability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Maintainability;

public sealed class TypeInOtherFileAnalyzerTests
{
	[Test]
	[Arguments("Order.cs", "class Order;")]
	[Arguments("Folder/Order.cs", "namespace A { class Order; }")]
	[Arguments("Order.Validation.cs", "partial class Order;")]
	[Arguments("Order{T}.cs", "class Order<T>;")]
	[Arguments("Order`1.cs", "class Order<T>;")]
	[Arguments("Order.cs", "class Order; class Order<T>;")]
	[Arguments("Order.cs", "class Order { class Item; enum State; }")]
	[Arguments("Order.cs", "class Order; file class Helper;")]
	[Arguments("Order.cs", "delegate void Changed();")]
	[Arguments("Other.g.cs", "class Order;")]
	public async Task WhenFileHasTheName_ShouldNotBeReported(string fileName, string source)
		=> await AnalyzerVerifier<TypeInOtherFileAnalyzer>.VerifyAsync([(fileName, source),]);

	[Test]
	[Arguments("class {|#0:Item|};")]
	[Arguments("struct {|#0:Item|};")]
	[Arguments("interface {|#0:Item|};")]
	[Arguments("enum {|#0:Item|};")]
	[Arguments("record {|#0:Item|};")]
	[Arguments("record struct {|#0:Item|};")]
	[Arguments("class Order; class {|#0:Item|};")]
	[Arguments("namespace A.B { class {|#0:Item|}; }")]
	public async Task WhenFileHasOtherName_ShouldBeReported(string source)
		=> await AnalyzerVerifier<TypeInOtherFileAnalyzer>.VerifyAsync([("Order.Item.cs", source),],
			expected: new DiagnosticResult(DiagnosticDescriptors.TypeInOtherFile)
				.WithLocation(0)
				.WithArguments("Item"));
}
