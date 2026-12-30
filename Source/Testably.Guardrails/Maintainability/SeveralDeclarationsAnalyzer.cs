using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports statements that declare several variables, fields or events.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SeveralDeclarationsAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.SeveralDeclarations);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeDeclaration, SyntaxKind.VariableDeclaration);
	}

	/// <remarks>
	///     Only the second variable is reported, because the code fix separates all of them.
	/// </remarks>
	private static void AnalyzeDeclaration(SyntaxNodeAnalysisContext context)
	{
		VariableDeclarationSyntax declaration = (VariableDeclarationSyntax)context.Node;
		if (declaration is
		    {
			    Variables.Count: > 1,
			    Parent: LocalDeclarationStatementSyntax or BaseFieldDeclarationSyntax,
		    })
		{
			SyntaxToken name = declaration.Variables[1].Identifier;
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.SeveralDeclarations,
				name.GetLocation(), name.ValueText));
		}
	}
}
