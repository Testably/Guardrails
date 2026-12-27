using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Complexity;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Complexity;

public sealed class MaxNestingDepthAnalyzerTests
{
	private const string AllowOneLevel = "dotnet_diagnostic.GRD1003.max_nesting_depth = 1";

	[Test]
	[Arguments("if (a) { } else if (a) { } else { }")]
	[Arguments("if (a) { } if (a) { }")]
	[Arguments("if (a) { _ = a ? 1 : 2; _ = n switch { _ => 1 }; }")]
	[Arguments("if (a) { using (null) { lock (this) { } } }")]
	public async Task WhenNotTooDeep_ShouldNotBeReported(string statement)
		=> await VerifyStatement(statement);

	[Test]
	[Arguments("if (a) { {|#0:if|} (a) { } }", "if")]
	[Arguments("if (a) { } else if (a) { {|#0:if|} (a) { } }", "if")]
	[Arguments("if (a) { } else { {|#0:if|} (a) { } }", "if")]
	[Arguments("if (a) { {|#0:if|} (a) { } else if (a) { } }", "if")]
	[Arguments("if (a) { {|#0:switch|} (n) { default: break; } }", "switch")]
	[Arguments("switch (n) { default: {|#0:for|} (; a;) { } break; }", "for")]
	[Arguments("for (; a;) { {|#0:foreach|} (int x in new int[0]) { } }", "foreach")]
	[Arguments("foreach (var (x, y) in new (int, int)[0]) { {|#0:while|} (a) { } }", "while")]
	[Arguments("while (a) { {|#0:do|} { } while (a); }", "do")]
	[Arguments("do { {|#0:try|} { } finally { } } while (a);", "try")]
	[Arguments("try { } catch { {|#0:if|} (a) { } }", "if")]
	[Arguments("if (a) { System.Action f = () => { {|#0:if|} (a) { } }; }", "if")]
	public async Task WhenTooDeep_ShouldBeReported(string statement, string keyword)
		=> await VerifyStatement(statement, Result(0, keyword, "MyClass.MyMethod(bool, int)", 1));

	[Test]
	public async Task WhenDepthExceedsTheDefault_ShouldReportTheOutermostStatement()
		=> await AnalyzerVerifier<MaxNestingDepthAnalyzer>.VerifyAsync(
			"""
			public class MyClass
			{
				public void MyMethod(bool a)
				{
					if (a) { if (a) { if (a) { if (a)
					{
						{|#0:if|} (a) { if (a) { } }
						{|#1:while|} (a) { }
					} } } }
				}
			}
			""",
			expected:
			[
				Result(0, "if", "MyClass.MyMethod(bool)", 4),
				Result(1, "while", "MyClass.MyMethod(bool)", 4),
			]);

	[Test]
	public async Task WhenInTopLevelStatements_ShouldNotIncludeTheTypes()
		=> await AnalyzerVerifier<MaxNestingDepthAnalyzer>.VerifyAsync(
			"""
			if (args.Length > 0) { {|#0:if|} (args.Length > 1) { } }

			public class MyClass
			{
				public void MyMethod(bool a) { if (a) { {|#1:if|} (a) { } } }
			}
			""", AllowOneLevel, OutputKind.ConsoleApplication,
			Result(0, "if", "<top-level-statements-entry-point>", 1),
			Result(1, "if", "MyClass.MyMethod(bool)", 1));

	private static async Task VerifyStatement(string statement, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<MaxNestingDepthAnalyzer>.VerifyAsync(
			$$"""
			  public class MyClass
			  {
			  	public void MyMethod(bool a, int n)
			  	{
			  		{{statement}}
			  	}
			  }
			  """, AllowOneLevel, expected: expected);

	private static DiagnosticResult Result(int location, string keyword, string member, int maximum)
		=> new DiagnosticResult(DiagnosticDescriptors.NestingDepth)
			.WithLocation(location)
			.WithArguments(keyword, member, maximum);
}
