using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports numbers and strings in comparisons and calculations that have no name.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MagicValueAnalyzer : DiagnosticAnalyzer
{
	private const string AllowedNumbersKey = "dotnet_diagnostic.GRD4014.allowed_numbers";
	private const string ReportStringsKey = "dotnet_diagnostic.GRD4014.report_strings";
	private const double RoundingError = 1e-9;
	private static readonly double[] DefaultAllowedNumbers = [-1, 0, 1, 2,];

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.MagicValue);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			// In a test, the value itself often says more than a name.
			if (!start.Compilation.IsTestProject())
			{
				start.RegisterSyntaxNodeAction(AnalyzeLiteral, SyntaxKind.NumericLiteralExpression,
					SyntaxKind.StringLiteralExpression);
			}
		});
	}

	private static void AnalyzeLiteral(SyntaxNodeAnalysisContext context)
	{
		LiteralExpressionSyntax literal = (LiteralExpressionSyntax)context.Node;
		ExpressionSyntax value = literal.Parent is PrefixUnaryExpressionSyntax sign &&
		                         sign.IsKind(SyntaxKind.UnaryMinusExpression)
			? sign
			: literal;
		if (!IsAllowed(literal, value, context) && IsInLogic(value, context) && !IsInNamedValue(value))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.MagicValue, value.GetLocation(), value));
		}
	}

	private static bool IsAllowed(LiteralExpressionSyntax literal, ExpressionSyntax value,
		SyntaxNodeAnalysisContext context)
	{
		if (literal.Token.Value is string text)
		{
			return text.Length == 0 ||
			       !context.Options.IsEnabled(literal.SyntaxTree, ReportStringsKey, defaultValue: true);
		}

		double number = Convert.ToDouble(literal.Token.Value, CultureInfo.InvariantCulture);
		number = value == literal ? number : -number;
		string[] allowed = context.Options.GetList(literal.SyntaxTree, AllowedNumbersKey).ToArray();
		if (IsConversion(value, number))
		{
			return true;
		}

		return allowed.Length > 0
			? allowed.Any(item => double.TryParse(item, NumberStyles.Float, CultureInfo.InvariantCulture,
				out double allowedNumber) && allowedNumber.Equals(number))
			: DefaultAllowedNumbers.Contains(number);
	}

	/// <summary>
	///     Whether the <paramref name="number" /> converts a unit, like in <c>milliseconds / 1000</c>.
	/// </summary>
	private static bool IsConversion(ExpressionSyntax value, double number)
	{
		double exponent = Math.Log10(number);
		return value.Parent!.Kind() is SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or
			       SyntaxKind.MultiplyAssignmentExpression or SyntaxKind.DivideAssignmentExpression &&
		       Math.Abs(exponent - Math.Round(exponent, MidpointRounding.ToEven)) < RoundingError;
	}

	/// <summary>
	///     Whether the <paramref name="value" />, or the constant that it is part of, decides about a result.
	/// </summary>
	private static bool IsInLogic(ExpressionSyntax value, SyntaxNodeAnalysisContext context)
	{
		SyntaxNode constant = value;
		while (constant.Parent is ExpressionSyntax parent &&
		       context.SemanticModel.GetConstantValue(parent, context.CancellationToken).HasValue)
		{
			constant = parent;
		}

		return constant.Parent switch
		{
			CaseSwitchLabelSyntax or ConstantPatternSyntax or RelationalPatternSyntax => true,
			BinaryExpressionSyntax binary
				=> IsComparison(binary) || (IsCalculation(binary) && !IsText(binary, context)),
			AssignmentExpressionSyntax assignment => IsCalculation(assignment) && !IsText(assignment, context),
			_ => false,
		};
	}

	private static bool IsComparison(SyntaxNode node)
		=> node.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression or
			SyntaxKind.LessThanExpression or SyntaxKind.LessThanOrEqualExpression or
			SyntaxKind.GreaterThanExpression or SyntaxKind.GreaterThanOrEqualExpression;

	private static bool IsCalculation(SyntaxNode node)
		=> node.Kind() is SyntaxKind.AddExpression or SyntaxKind.SubtractExpression or
			SyntaxKind.MultiplyExpression or SyntaxKind.DivideExpression or SyntaxKind.ModuloExpression or
			SyntaxKind.AddAssignmentExpression or SyntaxKind.SubtractAssignmentExpression or
			SyntaxKind.MultiplyAssignmentExpression or SyntaxKind.DivideAssignmentExpression or
			SyntaxKind.ModuloAssignmentExpression;

	private static bool IsText(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
		=> context.SemanticModel.GetTypeInfo(expression, context.CancellationToken).Type is
			{ SpecialType: SpecialType.System_String, };

	/// <remarks>
	///     The factors of a hash code have no meaning that a name could explain.
	/// </remarks>
	private static bool IsInNamedValue(SyntaxNode value)
		=> value.Ancestors().Any(ancestor => ancestor switch
		{
			FieldDeclarationSyntax field => field.Modifiers.Any(SyntaxKind.StaticKeyword),
			MethodDeclarationSyntax method => method.Identifier.ValueText is "GetHashCode",
			_ => false,
		});
}
