using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Reliability;

/// <summary>
///     Reports numbers and dates that an interpolated string or a concatenation formats with the current culture.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CultureDependentTextAnalyzer : DiagnosticAnalyzer
{
	private const string ReportIntegersKey = "dotnet_diagnostic.GRD5001.report_integers";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.CultureDependentText);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterOperationAction(AnalyzeInterpolatedString, OperationKind.InterpolatedString);
		context.RegisterOperationAction(AnalyzeConcatenation, OperationKind.Binary);
		context.RegisterOperationAction(AnalyzeAppend, OperationKind.CompoundAssignment);
	}

	private static void AnalyzeInterpolatedString(OperationAnalysisContext context)
	{
		if (context.Operation.Syntax is not InterpolatedStringExpressionSyntax interpolatedString ||
		    IsFormattedByReceiver(context.Operation))
		{
			return;
		}

		foreach (InterpolationSyntax interpolation in interpolatedString.Contents.OfType<InterpolationSyntax>())
		{
			Analyze(context, interpolation.Expression, interpolation.FormatClause?.FormatStringToken.ValueText);
		}
	}

	/// <remarks>
	///     A <see cref="System.FormattableString" /> or an interpolated string handler gets the unformatted values.
	///     CA1305 reports a handler that can take a culture.
	/// </remarks>
	private static bool IsFormattedByReceiver(IOperation interpolatedString)
	{
		IOperation? parent = interpolatedString.Parent;
		while (parent is IInterpolatedStringAdditionOperation)
		{
			parent = parent.Parent;
		}

		return parent is IInterpolatedStringHandlerCreationOperation or
			IConversionOperation { Type.Name: "FormattableString" or "IFormattable", };
	}

	private static void AnalyzeConcatenation(OperationAnalysisContext context)
	{
		IBinaryOperation operation = (IBinaryOperation)context.Operation;
		if (operation is
		    {
			    OperatorKind: BinaryOperatorKind.Add,
			    OperatorMethod: null,
			    Type.SpecialType: SpecialType.System_String,
		    })
		{
			Analyze(context, operation.LeftOperand.Syntax);
			Analyze(context, operation.RightOperand.Syntax);
		}
	}

	private static void AnalyzeAppend(OperationAnalysisContext context)
	{
		ICompoundAssignmentOperation operation = (ICompoundAssignmentOperation)context.Operation;
		if (operation is { OperatorMethod: null, Type.SpecialType: SpecialType.System_String, })
		{
			Analyze(context, operation.Value.Syntax);
		}
	}

	private static void Analyze(OperationAnalysisContext context, SyntaxNode value, string? format = null)
	{
		SemanticModel model = context.Operation.SemanticModel!;
		if (model.GetTypeInfo(value, context.CancellationToken).Type is { } type &&
		    CultureDependency.Exists(type,
			    !context.Options.IsEnabled(value.SyntaxTree, ReportIntegersKey) ||
			    IsNeverNegative(model, value, context.CancellationToken),
			    format))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.CultureDependentText,
				value.GetLocation(),
				type.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat)));
		}
	}

	private static bool IsNeverNegative(SemanticModel model, SyntaxNode value, CancellationToken cancellationToken)
		=> model.GetConstantValue(value, cancellationToken).Value is >= 0 or >= 0L ||
		   model.GetSymbolInfo(value, cancellationToken).Symbol is
			   IPropertySymbol { Name: "Length" or "LongLength" or "Count", } or
			   IMethodSymbol { Name: "Count" or "LongCount", };
}
