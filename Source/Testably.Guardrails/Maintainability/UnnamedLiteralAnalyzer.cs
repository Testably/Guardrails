using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports <see langword="true" />, <see langword="false" /> and <see langword="null" /> as arguments without a name.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnnamedLiteralAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.UnnamedLiteral);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterOperationAction(AnalyzeArgument, OperationKind.Argument);
	}

	private static void AnalyzeArgument(OperationAnalysisContext context)
	{
		IArgumentOperation operation = (IArgumentOperation)context.Operation;
		if (operation is not { ArgumentKind: ArgumentKind.Explicit, Parameter: { } parameter, } ||
		    GetArgument(operation.Syntax) is not
		    {
			    NameColon: null,
			    Parent: ArgumentListSyntax { Arguments.Count: > 1, },
		    } argument ||
		    !IsUnclearLiteral(argument.Expression) ||
		    !IsExplainedByName(parameter) ||
		    operation.IsInExpressionTree())
		{
			return;
		}

		string name = SyntaxFacts.GetKeywordKind(parameter.Name) is SyntaxKind.None
			? parameter.Name
			: "@" + parameter.Name;
		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.UnnamedLiteral,
			argument.GetLocation(),
			ImmutableDictionary<string, string?>.Empty.Add("Name", name),
			name, argument.Expression));
	}

	/// <remarks>
	///     For an argument like <c>null!</c>, the operation only refers to the <see langword="null" />.
	/// </remarks>
	private static ArgumentSyntax? GetArgument(SyntaxNode syntax)
		=> syntax switch
		{
			ArgumentSyntax argument => argument,
			{ Parent: PostfixUnaryExpressionSyntax { Parent: ArgumentSyntax argument, }, } => argument,
			_ => null,
		};

	private static bool IsUnclearLiteral(ExpressionSyntax expression)
		=> expression.Kind() switch
		{
			SyntaxKind.TrueLiteralExpression => true,
			SyntaxKind.FalseLiteralExpression => true,
			SyntaxKind.NullLiteralExpression => true,
			SyntaxKind.SuppressNullableWarningExpression
				=> IsUnclearLiteral(((PostfixUnaryExpressionSyntax)expression).Operand),
			_ => false,
		};

	/// <remarks>
	///     A generic parameter takes any value, like in <c>dictionary.Add(key, true)</c>, so its name explains nothing.
	///     The same applies to the operands of a comparison.
	/// </remarks>
	private static bool IsExplainedByName(IParameterSymbol parameter)
		=> parameter.OriginalDefinition.Type is not ITypeParameterSymbol &&
		   parameter.ContainingSymbol.Name is not ("Equals" or "ReferenceEquals");
}
