using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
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
		if (IsDelay(invocation.TargetMethod) &&
		    !invocation.Arguments.Any(argument => IsVirtualClock(argument) || IsInfinite(argument.Value)) &&
		    context.ContainingSymbol is IMethodSymbol method && method.IsTest())
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.DelayInTest,
				invocation.Syntax.GetLocation(),
				$"{invocation.TargetMethod.ContainingType.Name}.{invocation.TargetMethod.Name}", method.Name));
		}
	}

	private static bool IsDelay(IMethodSymbol method)
		=> method switch
		{
			{ Name: "Delay", ContainingType.Name: "Task", }
				=> method.ContainingNamespace.ToDisplayString() is "System.Threading.Tasks",
			{ Name: "Sleep", ContainingType.Name: "Thread", }
				=> method.ContainingNamespace.ToDisplayString() is "System.Threading",
			_ => false,
		};

	private static bool IsVirtualClock(IArgumentOperation argument)
		=> argument.Parameter?.Type.Name is "TimeProvider";

	/// <remarks>
	///     An infinite delay only ends with a cancellation, so it does not depend on the time.
	/// </remarks>
	private static bool IsInfinite(IOperation delay)
		=> delay.ConstantValue is { HasValue: true, Value: -1, } ||
		   delay is IFieldReferenceOperation { Field: { Name: "InfiniteTimeSpan", ContainingType.Name: "Timeout", }, };
}
