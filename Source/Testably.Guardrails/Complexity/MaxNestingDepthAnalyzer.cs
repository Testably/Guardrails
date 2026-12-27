using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Complexity;

/// <summary>
///     Reports control-flow statements that are nested too deeply.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MaxNestingDepthAnalyzer : DiagnosticAnalyzer
{
	private const int DefaultMaximum = 4;
	private const string MaximumKey = "dotnet_diagnostic.GRD1003.max_nesting_depth";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.NestingDepth);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCodeBlockAction(AnalyzeCodeBlock);
	}

	private static void AnalyzeCodeBlock(CodeBlockAnalysisContext context)
	{
		int maximum = context.Options.GetLimit(context.CodeBlock.SyntaxTree, MaximumKey, DefaultMaximum);
		new Walker(maximum, keyword => context.ReportDiagnostic(Diagnostic.Create(
				DiagnosticDescriptors.NestingDepth,
				keyword.GetLocation(),
				keyword.ValueText,
				context.OwningSymbol.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat),
				maximum)))
			.Visit(context.CodeBlock);
	}

	/// <remarks>
	///     Statements inside a reported one are skipped, because they are only too deep as a consequence.
	/// </remarks>
	private sealed class Walker(int maximum, Action<SyntaxToken> report) : CSharpSyntaxWalker
	{
		private int _depth;

		public override void DefaultVisit(SyntaxNode node)
		{
			SyntaxToken keyword = GetControlFlowKeyword(node);
			if (keyword.IsKind(SyntaxKind.None))
			{
				base.DefaultVisit(node);
				return;
			}

			if (_depth == maximum)
			{
				report(keyword);
				return;
			}

			_depth++;
			base.DefaultVisit(node);
			_depth--;
		}

		// The members of a type are analyzed on their own. The walker only gets here from top-level statements.
		public override void VisitClassDeclaration(ClassDeclarationSyntax node) { }
		public override void VisitStructDeclaration(StructDeclarationSyntax node) { }
		public override void VisitRecordDeclaration(RecordDeclarationSyntax node) { }
		public override void VisitInterfaceDeclaration(InterfaceDeclarationSyntax node) { }

		private static SyntaxToken GetControlFlowKeyword(SyntaxNode node)
			=> node switch
			{
				// An `else if` continues the chain on the same level.
				IfStatementSyntax { Parent: not ElseClauseSyntax, } statement => statement.IfKeyword,
				SwitchStatementSyntax statement => statement.SwitchKeyword,
				ForStatementSyntax statement => statement.ForKeyword,
				CommonForEachStatementSyntax statement => statement.ForEachKeyword,
				WhileStatementSyntax statement => statement.WhileKeyword,
				DoStatementSyntax statement => statement.DoKeyword,
				TryStatementSyntax statement => statement.TryKeyword,
				_ => default,
			};
	}
}
