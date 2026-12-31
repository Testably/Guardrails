using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports files with more than one test class.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SeveralTestClassesAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.SeveralTestClasses);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeFile, SyntaxKind.CompilationUnit);
	}

	private static void AnalyzeFile(SyntaxNodeAnalysisContext context)
	{
		foreach (ClassDeclarationSyntax testClass in context.Node
			         .DescendantNodes(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or
				         TypeDeclarationSyntax)
			         .OfType<ClassDeclarationSyntax>()
			         .Where(type => ContainsTest(context, type))
			         .Skip(1))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.SeveralTestClasses,
				testClass.Identifier.GetLocation(), testClass.Identifier.ValueText));
		}
	}

	/// <remarks>
	///     Another part of the class can contain its tests, so this only checks the methods in the file.
	/// </remarks>
	private static bool ContainsTest(SyntaxNodeAnalysisContext context, ClassDeclarationSyntax type)
		=> type.Members
			.OfType<MethodDeclarationSyntax>()
			.Any(method => context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)
				?.IsTest() == true);
}
