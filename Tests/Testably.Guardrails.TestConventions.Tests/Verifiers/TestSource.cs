namespace Testably.Guardrails.TestConventions.Tests.Verifiers;

/// <summary>
///     Adds the attributes of the test frameworks to the source, so that no test has to download their packages.
/// </summary>
public static class TestSource
{
	private const string Frameworks =
		"""
		namespace TUnit.Core
		{
			public class TestAttribute : System.Attribute;
		}
		namespace Xunit
		{
			public class FactAttribute : System.Attribute;
			public class TheoryAttribute : FactAttribute;
		}
		namespace NUnit.Framework
		{
			public class TestAttribute : System.Attribute;
			public class TestCaseAttribute : System.Attribute;
			public class TestCaseSourceAttribute : System.Attribute;
			public class TheoryAttribute : System.Attribute;
		}
		namespace Microsoft.VisualStudio.TestTools.UnitTesting
		{
			public class TestMethodAttribute : System.Attribute;
		}
		namespace Other
		{
			public class TestAttribute : System.Attribute;
			public class TestCaseAttribute : System.Attribute;
			public class FactAttribute : System.Attribute;
			public class TestMethodAttribute : System.Attribute;
		}
		""";

	public static string Create(string source)
		=> $"using System;\nusing System.Threading;\nusing System.Threading.Tasks;\nusing TUnit.Core;\n\n{source}\n\n{Frameworks}\n"
			.ReplaceLineEndings();
}
