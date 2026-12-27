using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Architecture;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Architecture;

public sealed class ForbiddenDependencyAnalyzerTests
{
	private const string ForbidInfrastructure = "guardrails.forbidden_namespaces = MyApp.Infrastructure.*";

	private const string Infrastructure =
		"""

		namespace MyApp.Infrastructure
		{
			public class Database { public static int Count; public class Row { } }
			public class StoredAttribute : System.Attribute { }
			public static class Extensions { public static void Save(this object value) { } }
		}

		namespace MyApp.Infrastructure.Sql { public class Table<T> { } }
		namespace MyApp.InfrastructureTools { public class Tool { } }
		namespace MyApp.Shared
		{
			public class Provider { public static MyApp.Infrastructure.Database Create() => null; }
		}
		""";

	[Test]
	public async Task WhenAttributeHasNoFrom_ShouldApplyToTheWholeProject()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(To = "MyApp.Infrastructure")]

			class NoNamespace { MyApp.Infrastructure.{|#0:Database|} _field; }

			namespace MyApp.Domain
			{
				class Order { MyApp.Infrastructure.{|#1:Database|} _field; MyApp.Infrastructure.Sql.Table<int> _table; }
			}
			""", null,
			Result(0, "<global namespace>", "MyApp.Infrastructure.Database"),
			Result(1, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			// The provider in MyApp.Shared
			Result(2, "MyApp.Shared", "MyApp.Infrastructure.Database"));

	[Test]
	public async Task WhenAttributeHasNoTo_ShouldBeIgnored()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(From = "MyApp.*")]

			namespace MyApp.Domain { class Order { MyApp.Infrastructure.Database _field; } }
			""");

	[Test]
	public async Task WhenAttributeMatchesFrom_ShouldReportWithReason()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(From = "MyApp.Web", To = "MyApp.Domain")]
			[assembly: ForbiddenDependency(From = "MyApp.Domain.*", To = "MyApp.Infrastructure.*", Reason = "keep it pure")]

			namespace MyApp.Domain { class Order { MyApp.Infrastructure.{|#0:Database|} _field; } }
			namespace MyApp.Domain.Orders { class Order { MyApp.Infrastructure.Sql.{|#1:Table<int>|} _field; } }
			namespace MyApp.Web { class Order { MyApp.Infrastructure.Database _field; } }
			""", null,
			Result(0, "MyApp.Domain", "MyApp.Infrastructure.Database", ": keep it pure"),
			Result(1, "MyApp.Domain.Orders", "MyApp.Infrastructure.Sql.Table<int>", ": keep it pure"));

	[Test]
	public async Task WhenConfiguredNamespacesDoNotMatch_ShouldNotBeReported()
		=> await Verify(
			"""
			using MyApp.InfrastructureTools;

			namespace MyApp.Domain { class Order { Tool _tool; System.Collections.Generic.List<int> _list; } }
			""", "guardrails.forbidden_namespaces = , MyApp.Infra, MyApp.Infrastructure.Sq.*");

	[Test]
	public async Task WhenForbiddenNamespaceUsesItself_ShouldNotBeReported()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(From = "MyApp.*", To = "MyApp.Infrastructure.*")]

			namespace MyApp.Infrastructure { class Order { Database _field; Sql.Table<int> _table; } }
			""", null,
			Result(2, "MyApp.Shared", "MyApp.Infrastructure.Database"));

	[Test]
	public async Task WhenNamed_ShouldBeReported()
		=> await Verify(
			"""
			using System.Collections.Generic;
			using {|#0:MyApp.Infrastructure|};
			using static {|#1:MyApp.Infrastructure.Database|};
			using Db = {|#3:MyApp.Infrastructure.Database|};

			namespace MyApp.Domain
			{
				[{|#4:Stored|}]
				class Order : {|#5:Database|}
				{
					private List<{|#6:Database|}> _databases;
					private {|#7:Database|}.Row _row;
					private {|#8:Db|} _alias;
					private int _count = {|#9:Database|}.Count;
				}
			}
			""", ForbidInfrastructure,
			Result(0, "MyApp.Domain", "MyApp.Infrastructure"),
			Result(1, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(2, "MyApp.Shared", "MyApp.Infrastructure.Database"),
			Result(3, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(4, "MyApp.Domain", "MyApp.Infrastructure.StoredAttribute"),
			Result(5, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(6, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(7, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(8, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(9, "MyApp.Domain", "MyApp.Infrastructure.Database"));

	[Test]
	public async Task WhenOnlyInferred_ShouldNotBeReported()
		=> await Verify(
			"""
			namespace MyApp.Domain
			{
				class Order { void Load() { var database = MyApp.Shared.Provider.Create(); } }
			}
			""", ForbidInfrastructure,
			Result(2, "MyApp.Shared", "MyApp.Infrastructure.Database"));

	[Test]
	public async Task WhenUsingIsInsideTheNamespace_ShouldOnlyApplyToIt()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(From = "MyApp.Domain", To = "MyApp.Infrastructure.*")]

			namespace MyApp.Web { using MyApp.Infrastructure; class Page { } }
			namespace MyApp.Domain { using {|#0:MyApp.Infrastructure|}; class Order { } }
			""", null,
			Result(0, "MyApp.Domain", "MyApp.Infrastructure"));

	private static async Task Verify(string source, string? editorConfig = null, params DiagnosticResult[] expected)
	{
		// Rules for the whole project also cover the provider, which is marked as location 2 when it is expected.
		bool expectsProvider = Array.Exists(expected,
			result => result.MessageArguments?[0] is "MyApp.Shared");
		string infrastructure = expectsProvider
			? Infrastructure.Replace("MyApp.Infrastructure.Database Create", "MyApp.Infrastructure.{|#2:Database|} Create")
			: Infrastructure;
		await AnalyzerVerifier<ForbiddenDependencyAnalyzer>.VerifyAsync(source + infrastructure, editorConfig,
			OutputKind.DynamicallyLinkedLibrary, expected);
	}

	private static DiagnosticResult Result(int location, string source, string target, string reason = "")
		=> new DiagnosticResult(DiagnosticDescriptors.ForbiddenDependency)
			.WithLocation(location)
			.WithArguments(source, target, reason);
}
