using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Reliability;

/// <summary>
///     Reports code that blocks the thread until a task is completed.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BlockingOnAsyncCodeAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.BlockingOnAsyncCode);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterOperationAction(
			operation => Analyze(operation, ((IInvocationOperation)operation.Operation).TargetMethod,
				((IInvocationOperation)operation.Operation).Instance),
			OperationKind.Invocation);
		context.RegisterOperationAction(
			operation => Analyze(operation, ((IPropertyReferenceOperation)operation.Operation).Property,
				((IPropertyReferenceOperation)operation.Operation).Instance),
			OperationKind.PropertyReference);
	}

	private static void Analyze(OperationAnalysisContext context, ISymbol member, IOperation? instance)
	{
		if (!IsBlocking(member) || IsAllowed(context, member, instance))
		{
			return;
		}

		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.BlockingOnAsyncCode,
			context.Operation.GetMemberLocation(),
			$"{member.ContainingType.Name}.{member.Name}"));
	}

	private static bool IsBlocking(ISymbol member)
		=> member switch
		{
			{ Name: "Result", ContainingType.Name: "Task" or "ValueTask", } or
				{ Name: "Wait" or "WaitAll" or "WaitAny", ContainingType.Name: "Task", }
				=> IsInNamespace(member, "System.Threading.Tasks"),
			{
				Name: "GetResult",
				ContainingType.Name: "TaskAwaiter" or "ValueTaskAwaiter" or
				"ConfiguredTaskAwaiter" or "ConfiguredValueTaskAwaiter",
			} => IsInNamespace(member, "System.Runtime.CompilerServices"),
			_ => false,
		};

	private static bool IsAllowed(OperationAnalysisContext context, ISymbol member, IOperation? instance)
		=> context.Operation.Parent is INameOfOperation ||
		   // An awaiter that wraps another one.
		   context.ContainingSymbol.Name is "GetResult" ||
		   (ReturnsTask(GetContainingFunction(context)) && IsCoveredByMicrosoft(member)) ||
		   (instance is not null && IsKnownToBeCompleted(instance));

	private static bool IsInNamespace(ISymbol member, string @namespace)
		=> string.Equals(member.ContainingNamespace.ToDisplayString(), @namespace, StringComparison.Ordinal);

	private static IMethodSymbol? GetContainingFunction(OperationAnalysisContext context)
	{
		for (IOperation? parent = context.Operation.Parent; parent is not null; parent = parent.Parent)
		{
			switch (parent)
			{
				case IAnonymousFunctionOperation lambda:
					return lambda.Symbol;
				case ILocalFunctionOperation localFunction:
					return localFunction.Symbol;
			}
		}

		return context.ContainingSymbol as IMethodSymbol;
	}

	private static bool ReturnsTask(IMethodSymbol? function)
		=> function?.ReturnType.Name is "Task" or "ValueTask" or "IAsyncEnumerable";

	/// <summary>
	///     Whether CA1849 reports the <paramref name="member" /> in a function that returns a task.
	/// </summary>
	private static bool IsCoveredByMicrosoft(ISymbol member)
		=> member.ContainingType switch
		{
			{ Name: "TaskAwaiter", IsGenericType: false, } => true,
			{ Name: "Task", } => member is not IMethodSymbol { Name: "Wait", } wait ||
			                     wait.Parameters.All(parameter => parameter.Type.Name is "CancellationToken"),
			_ => false,
		};

	private static bool IsKnownToBeCompleted(IOperation instance)
	{
		// From `task.ConfigureAwait(false).GetAwaiter()` to `task`
		while (instance is IInvocationOperation { Instance: { } receiver, })
		{
			instance = receiver;
		}

		return IsParameterOfContinuation(instance) || IsCheckedBefore(instance.Syntax);
	}

	private static bool IsParameterOfContinuation(IOperation task)
	{
		if (task is not IParameterReferenceOperation { Parameter: { } parameter, })
		{
			return false;
		}

		IOperation? function = task.Parent;
		while (function is not null &&
		       !(function is IAnonymousFunctionOperation lambda &&
		         SymbolEqualityComparer.Default.Equals(lambda.Symbol, parameter.ContainingSymbol)))
		{
			function = function.Parent;
		}

		return function?.Parent?.Parent?.Parent is IInvocationOperation { TargetMethod.Name: "ContinueWith", };
	}

	private static bool IsCheckedBefore(SyntaxNode task)
		=> task.FirstAncestorOrSelf<MemberDeclarationSyntax>() is { } member &&
		   member.DescendantNodes()
			   .TakeWhile(node => node.SpanStart < task.SpanStart)
			   .OfType<MemberAccessExpressionSyntax>()
			   .Any(access => IsCheckOfCompletion(access) && SyntaxFactory.AreEquivalent(access.Expression, task));

	/// <summary>
	///     Whether the <paramref name="access" /> is like <c>task.IsCompleted</c> or part of
	///     <c>task.Status == TaskStatus.RanToCompletion</c>.
	/// </summary>
	private static bool IsCheckOfCompletion(MemberAccessExpressionSyntax access)
		=> access.Name.Identifier.ValueText switch
		{
			"IsCompleted" or "IsCompletedSuccessfully" => true,
			"Status" => access.Parent is IsPatternExpressionSyntax or
				            BinaryExpressionSyntax &&
			            access.Parent.DescendantNodes()
				            .OfType<IdentifierNameSyntax>()
				            .Any(name => name.Identifier.ValueText is "RanToCompletion"),
			_ => false,
		};
}
