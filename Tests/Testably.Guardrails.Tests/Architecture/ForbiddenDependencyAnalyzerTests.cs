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

		namespace MyApp.Infrastructure.Sql { public class Table<T> { } public struct Page { } }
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
	[Arguments("""From = "MyApp.*" """, "'To' is missing")]
	[Arguments("""To = "MyApp.Infra*" """,
		"'MyApp.Infra*' in 'To' is no namespace, which can only end with '.*' as wildcard")]
	[Arguments("""To = " MyApp.Infrastructure" """,
		"' MyApp.Infrastructure' in 'To' is no namespace, which can only end with '.*' as wildcard")]
	[Arguments("""From = "*.Domain", To = "MyApp.Infrastructure" """,
		"'*.Domain' in 'From' is no namespace, which can only end with '.*' as wildcard")]
	[Arguments("""From = "MyApp.Domain.*", To = "MyApp.*" """,
		"'MyApp.*' includes the restricted code itself, which can always use its own namespace")]
	[Arguments("""To = "*" """,
		"'*' includes the restricted code itself, which can always use its own namespace")]
	public async Task WhenAttributeIsInvalid_ShouldReportTheConfiguration(string arguments, string problem)
		=> await Verify(
			$$"""
			  using Testably.Guardrails;
			  [assembly: {|#0:ForbiddenDependency({{arguments}})|}]

			  namespace MyApp.Domain { class Order { MyApp.Infrastructure.Database _field; } }
			  """, null,
			new DiagnosticResult(DiagnosticDescriptors.InvalidConfiguration).WithLocation(0).WithArguments(problem));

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
	public async Task WhenAttributeIsFromAnotherNamespace_ShouldBeIgnored()
		=> await Verify(
			"""
			[assembly: Testably.Other.ForbiddenDependency(To = "MyApp.Infrastructure.*")]

			namespace Testably.Other
			{
				public class ForbiddenDependencyAttribute : System.Attribute { public string To { get; set; } }
			}
			namespace MyApp.Domain { class Order { MyApp.Infrastructure.Database _field; } }
			""");

	[Test]
	public async Task WhenConfiguredNamespacesDoNotMatch_ShouldNotBeReported()
		=> await Verify(
			"""
			using MyApp.InfrastructureTools;

			namespace MyApp.Domain { class Order { Tool _tool; System.Collections.Generic.List<int> _list; } }
			""", "guardrails.forbidden_namespaces = , MyApp.Infra, MyApp.Infrastructure.Sq.*");

	[Test]
	public async Task WhenConfiguredNamespacesAreInvalid_ShouldReportEachOnce()
		=> await AnalyzerVerifier<ForbiddenDependencyAnalyzer>.VerifyAsync(
			[("A.cs", "class A { }"), ("B.cs", "class B { }"),],
			"guardrails.forbidden_namespaces = MyApp.Infra*, *, MyApp.Infrastructure.*",
			OutputKind.DynamicallyLinkedLibrary,
			new DiagnosticResult(DiagnosticDescriptors.InvalidConfiguration).WithArguments(
				"'MyApp.Infra*' in 'guardrails.forbidden_namespaces' is no namespace, which can only end with '.*' as wildcard"),
			new DiagnosticResult(DiagnosticDescriptors.InvalidConfiguration).WithArguments(
				"'*' in 'guardrails.forbidden_namespaces' is no namespace, which can only end with '.*' as wildcard"));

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
	[Arguments("{|CS1525:,|}")]
	[Arguments("null,")]
	public async Task WhenFromHasNoValue_ShouldNotApplyToTheWholeProject(string value)
		=> await Verify(
			$$"""
			  using Testably.Guardrails;
			  [assembly: {|#0:ForbiddenDependency(From = {{value}} To = "MyApp.Infrastructure.*")|}]

			  namespace MyApp.Domain { class Order { MyApp.Infrastructure.Database _field; } }
			  """, null,
			new DiagnosticResult(DiagnosticDescriptors.InvalidConfiguration).WithLocation(0)
				.WithArguments("'From' has no value"));

	[Test]
	public async Task WhenGenerated_ShouldNotBeReported()
		=> await Verify(
			"""
			// <auto-generated/>
			namespace MyApp.Domain { class Order { MyApp.Infrastructure.Database _field; } }
			""", ForbidInfrastructure);

	[Test]
	public async Task WhenHiddenInConstructedType_ShouldBeReported()
		=> await Verify(
			"""
			using System.Collections.Generic;
			using Rows = System.Collections.Generic.List<MyApp.Infrastructure.{|#0:Database|}>;
			using Databases = MyApp.Infrastructure.{|#1:Database|}[];
			using Pair = (MyApp.Infrastructure.{|#3:Database|} Left, int Right);
			using static System.Collections.Generic.List<MyApp.Infrastructure.{|#4:Database|}>;
			using unsafe Pointer = MyApp.Infrastructure.Sql.{|#5:Page|}*;

			namespace MyApp.Domain { class Order { } }
			""", ForbidInfrastructure,
			Result(5, "MyApp.Domain", "MyApp.Infrastructure.Sql.Page"),
			Result(0, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(1, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(2, "MyApp.Shared", "MyApp.Infrastructure.Database"),
			Result(3, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(4, "MyApp.Domain", "MyApp.Infrastructure.Database"));

	[Test]
	public async Task WhenImportedByGlobalUsing_ShouldBeReportedAtTheUsage()
		=> await AnalyzerVerifier<ForbiddenDependencyAnalyzer>.VerifyAsync(
			[
				("GlobalUsings.cs",
					"""
					global using Testably.Guardrails;
					global using MyApp.Infrastructure;
					global using static MyApp.Infrastructure.Database;
					global using Rows = System.Collections.Generic.List<MyApp.Infrastructure.Database[]>;
					[assembly: ForbiddenDependency(From = "MyApp.Domain.*", To = "MyApp.Infrastructure.*")]
					"""),
				("Order.cs",
					"""
					namespace MyApp.Domain
					{
						class Order
						{
							private {|#0:Rows|} _rows;
							private int _count = {|#1:Count|};
							private bool _isStored = 5.{|#2:IsStored|};
							public void Save() { this.{|#3:Save|}(1); }
							private static int Own;
							public int Other() => Own + Order.Own + System.Math.Abs(1) + new[] { 1, }.Length;
						}
					}
					"""),
				("Infrastructure.cs",
					"""
					namespace MyApp.Infrastructure
					{
						public class Database { public static int Count; }
						public static class Extensions
						{
							public static void Save(this object value, int count) { }
							extension(int value) { public bool IsStored => true; }
						}
					}
					"""),
			], null, OutputKind.DynamicallyLinkedLibrary,
			Result(0, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(1, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(2, "MyApp.Domain", "MyApp.Infrastructure.Extensions"),
			Result(3, "MyApp.Domain", "MyApp.Infrastructure.Extensions"));

	[Test]
	public async Task WhenInheritedNestedTypeIsUsed_ShouldBeReported()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(From = "MyApp.Domain", To = "MyApp.Infrastructure.*")]

			namespace MyApp.Web { class Derived : MyApp.Infrastructure.Database { } }
			namespace MyApp.Domain { class Order { MyApp.Web.Derived.{|#0:Row|} _row; } }
			""", null,
			Result(0, "MyApp.Domain", "MyApp.Infrastructure.Database.Row"));

	[Test]
	public async Task WhenNamed_ShouldBeReported()
		=> await Verify(
			"""
			using System.Collections.Generic;
			using {|#0:MyApp.Infrastructure|};
			using static MyApp.Infrastructure.{|#1:Database|};
			using Db = MyApp.Infrastructure.{|#3:Database|};

			namespace MyApp.Domain
			{
				[{|#4:Stored|}]
				class Order : {|#5:Database|}
				{
					private List<{|#6:Database|}> _databases;
					private {|#7:Database|}.Row _row;
					private {|#8:Db|} _alias;
					private int _count = {|#9:Database|}.Count;
					private object _created = new {|#10:Database|}.Row().ToString() + nameof(MyApp.Infrastructure.{|#11:Database|}.Row);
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
			Result(9, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(10, "MyApp.Domain", "MyApp.Infrastructure.Database"),
			Result(11, "MyApp.Domain", "MyApp.Infrastructure.Database"));

	[Test]
	public async Task WhenNamespaceIsWrittenDifferently_ShouldBeReported()
		=> await Verify(
			"""
			using Testably.Guardrails;
			[assembly: ForbiddenDependency(From = "MyApp.Domain.event", To = "MyApp.Infrastructure.*")]

			namespace MyApp . Domain
			{
				namespace @event { class Order { MyApp.Infrastructure.{|#0:Database|} _field; } }
			}
			""", null,
			Result(0, "MyApp.Domain.event", "MyApp.Infrastructure.Database"));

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
	public async Task WhenUsingIsForReferencedAssembly_ShouldNotRepeatItForEachMember()
		=> await Verify(
			"""
			using {|#0:System.Linq|};

			namespace MyApp.Domain { class Order { int Count(int[] values) => values.Skip(1).Count(); } }
			""", "guardrails.forbidden_namespaces = System.Linq",
			Result(0, "MyApp.Domain", "System.Linq"));

	[Test]
	public async Task WhenUsingIsInTheSameFile_ShouldNotRepeatItForEachMember()
		=> await Verify(
			"""
			using {|#0:MyApp.Infrastructure|};
			using static MyApp.Infrastructure.{|#1:Database|};

			namespace MyApp.Domain { class Order { void Load() { this.Save(); int count = Count; } } }
			""", ForbidInfrastructure,
			Result(0, "MyApp.Domain", "MyApp.Infrastructure"),
			Result(1, "MyApp.Domain", "MyApp.Infrastructure.Database"),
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
