using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Testably.Guardrails.Generators;

namespace Testably.Guardrails.Tests.Generators;

public sealed class AttributesGeneratorTests
{
	private const string Usage =
		"""
		using Testably.Guardrails;

		[assembly: ForbiddenDependency(From = "A.*", To = "B.*", Reason = "layers")]
		[assembly: ForbiddenDependency(To = "C")]

		[AllowComplexity(Max = 20, Reason = "class")]
		public class MyClass
		{
			[AllowComplexity]
			public MyClass() { }

			[AllowComplexity(Max = 30)]
			public int MyProperty => 1;

			[AllowComplexity(Max = 40)]
			public void MyMethod() { }

			[AllowComplexity]
			public int MyField;

			[AllowComplexity]
			public event System.Action MyEvent { add { } remove { } }
		}

		[AllowComplexity]
		public interface IMyInterface { }

		[AllowComplexity(Max = 50)]
		public struct MyStruct { }
		""";

	[Test]
	[Arguments(LanguageVersion.CSharp7_3)]
	[Arguments(LanguageVersion.Latest)]
	public async Task Attributes_ShouldCompile(LanguageVersion languageVersion)
	{
		Compilation compilation = Generate(Usage, languageVersion);

		await That(Problems(compilation)).IsEmpty();
	}

	[Test]
	public async Task Attributes_ShouldNotBeEmittedIntoTheAssembly()
	{
		Compilation compilation = Generate(Usage, LanguageVersion.Latest);
		using MemoryStream stream = new();
		compilation.Emit(stream);
		stream.Position = 0;
		using PEReader peReader = new(stream);
		MetadataReader reader = peReader.GetMetadataReader();

		IEnumerable<string> appliedAttributes = reader.CustomAttributes
			.Select(handle => reader.GetCustomAttribute(handle).Constructor)
			.Where(constructor => constructor.Kind == HandleKind.MethodDefinition)
			.Select(constructor => reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType())
			.Select(type => reader.GetString(reader.GetTypeDefinition(type).Name))
			.Where(name => name is "ForbiddenDependencyAttribute" or "AllowComplexityAttribute");

		await That(appliedAttributes).IsEmpty()
			.Because("the attributes are only meant for the analyzers");
	}

	[Test]
	public async Task WhenExcluded_ShouldNotDeclareTheAttributes()
	{
		Compilation compilation = Generate("", LanguageVersion.Latest, "GUARDRAILS_EXCLUDE_ATTRIBUTES");

		await That(compilation.GetTypeByMetadataName("Testably.Guardrails.AllowComplexityAttribute")).IsNull();
		await That(compilation.GetTypeByMetadataName("Testably.Guardrails.ForbiddenDependencyAttribute")).IsNull();
	}

	private static Compilation Generate(string source, LanguageVersion languageVersion, params string[] symbols)
	{
		CSharpParseOptions parseOptions = new(languageVersion, preprocessorSymbols: symbols);
		CSharpCompilation compilation = CSharpCompilation.Create("Consumer",
			[CSharpSyntaxTree.ParseText(source, parseOptions),],
			((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
			.Split(Path.PathSeparator)
			.Select(path => MetadataReference.CreateFromFile(path)),
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

		CSharpGeneratorDriver.Create([new AttributesGenerator().AsSourceGenerator(),], parseOptions: parseOptions)
			.RunGeneratorsAndUpdateCompilation(compilation, out Compilation result, out _);
		return result;
	}

	private static IEnumerable<string> Problems(Compilation compilation)
		=> compilation.GetDiagnostics()
			.Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
			.Select(diagnostic => diagnostic.ToString());
}
