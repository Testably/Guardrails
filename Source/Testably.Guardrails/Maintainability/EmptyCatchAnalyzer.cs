using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports exceptions that are ignored without an explanation.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class EmptyCatchAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.EmptyCatch);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeCatch, SyntaxKind.CatchClause);
	}

	private static void AnalyzeCatch(SyntaxNodeAnalysisContext context)
	{
		CatchClauseSyntax catchClause = (CatchClauseSyntax)context.Node;
		if (catchClause.Block.Statements.All(IsEmpty) && !catchClause.DescendantTrivia().ContainComment())
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.EmptyCatch,
				catchClause.CatchKeyword.GetLocation()));
		}
	}

	private static bool IsEmpty(StatementSyntax statement)
		=> statement is EmptyStatementSyntax || (statement is BlockSyntax block && block.Statements.All(IsEmpty));
}
