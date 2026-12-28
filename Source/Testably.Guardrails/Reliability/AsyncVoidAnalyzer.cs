using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Reliability;

/// <summary>
///     Reports methods, local functions and lambdas that are <c>async void</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AsyncVoidAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.AsyncVoid);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
		context.RegisterOperationAction(AnalyzeLocalFunction, OperationKind.LocalFunction);
		context.RegisterOperationAction(AnalyzeLambda, OperationKind.AnonymousFunction);
	}

	private static void AnalyzeMethod(SymbolAnalysisContext context)
	{
		IMethodSymbol method = (IMethodSymbol)context.Symbol;
		// The symbol action runs for both parts of a partial method.
		if (IsAsyncVoid(method) && method.PartialImplementationPart is null && !method.IsOverrideOrImplementation())
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.AsyncVoid, method.Locations[0],
				$"'{method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat)}'"));
		}
	}

	private static void AnalyzeLocalFunction(OperationAnalysisContext context)
	{
		IMethodSymbol function = ((ILocalFunctionOperation)context.Operation).Symbol;
		if (IsAsyncVoid(function))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.AsyncVoid, function.Locations[0],
				$"'{function.Name}'"));
		}
	}

	private static void AnalyzeLambda(OperationAnalysisContext context)
	{
		IAnonymousFunctionOperation lambda = (IAnonymousFunctionOperation)context.Operation;
		if (IsAsyncVoid(lambda.Symbol) &&
		    lambda.Parent is not IDelegateCreationOperation { Parent: IEventAssignmentOperation, })
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.AsyncVoid,
				((AnonymousFunctionExpressionSyntax)lambda.Syntax).AsyncKeyword.GetLocation(),
				"This lambda"));
		}
	}

	private static bool IsAsyncVoid(IMethodSymbol method)
		=> method is { IsAsync: true, ReturnsVoid: true, } && !IsEventHandler(method);

	/// <remarks>
	///     The arguments of the events in WinUI do not derive from <see cref="EventArgs" />.
	/// </remarks>
	private static bool IsEventHandler(IMethodSymbol method)
		=> method.Parameters.Length == 2 &&
		   method.Parameters[1].Type.Name.EndsWith("EventArgs", StringComparison.Ordinal);
}
