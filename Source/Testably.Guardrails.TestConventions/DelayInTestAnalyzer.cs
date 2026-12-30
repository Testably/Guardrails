using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports tests that wait for real time to pass.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DelayInTestAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.DelayInTest);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
	}

	private static void AnalyzeInvocation(OperationAnalysisContext context)
	{
		IInvocationOperation invocation = (IInvocationOperation)context.Operation;
		if (WaitsForRealTime(invocation) && context.ContainingSymbol is IMethodSymbol method && method.IsTest())
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.DelayInTest,
				invocation.Syntax.GetLocation(),
				$"{invocation.TargetMethod.ContainingType.Name}.{invocation.TargetMethod.Name}", method.Name));
		}
	}

	private static bool WaitsForRealTime(IInvocationOperation invocation)
		=> IsDelay(invocation.TargetMethod) &&
		   !invocation.Arguments.Any(argument => IsVirtualClock(argument) || IsInfinite(argument.Value)) &&
		   !IsTimeLimit(invocation) && !IsPolling(invocation.Syntax);

	private static bool IsDelay(IMethodSymbol method)
		=> method switch
		{
			{ Name: "Delay", ContainingType.Name: "Task", }
				=> method.ContainingNamespace.ToDisplayString() is "System.Threading.Tasks",
			{ Name: "Sleep", ContainingType.Name: "Thread", }
				=> method.ContainingNamespace.ToDisplayString() is "System.Threading",
			_ => false,
		};

	/// <remarks>
	///     In <c>Task.WhenAny(task, Task.Delay(1000))</c>, the test only waits for the delay when it fails.
	/// </remarks>
	private static bool IsTimeLimit(IInvocationOperation delay)
		=> delay.Syntax.Parent is ArgumentSyntax
		   {
			   Parent: ArgumentListSyntax { Parent: InvocationExpressionSyntax whenAny, } arguments,
		   } &&
		   GetMethod(delay.SemanticModel!, whenAny) is { Name: "WhenAny", ContainingType.Name: "Task", } &&
		   arguments.Arguments.Any(argument => GetMethod(delay.SemanticModel!, argument.Expression) is not { } method ||
		                                       !IsDelay(method));

	/// <remarks>
	///     A <see langword="while" /> loop ends as soon as its condition allows it, so the delay is only the time between
	///     two checks.
	/// </remarks>
	private static bool IsPolling(SyntaxNode delay)
		=> delay.Ancestors()
			.TakeWhile(ancestor => ancestor is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
			.Any(ancestor => ancestor is WhileStatementSyntax or DoStatementSyntax);

	private static IMethodSymbol? GetMethod(SemanticModel model, ExpressionSyntax expression)
		=> model.GetSymbolInfo(expression).Symbol as IMethodSymbol;

	private static bool IsVirtualClock(IArgumentOperation argument)
		=> argument.Parameter?.Type.Name is "TimeProvider";

	/// <remarks>
	///     An infinite delay only ends with a cancellation, so it does not depend on the time.
	/// </remarks>
	private static bool IsInfinite(IOperation delay)
		=> delay.ConstantValue is { HasValue: true, Value: -1, } ||
		   delay is IFieldReferenceOperation { Field: { Name: "InfiniteTimeSpan", ContainingType.Name: "Timeout", }, };
}
