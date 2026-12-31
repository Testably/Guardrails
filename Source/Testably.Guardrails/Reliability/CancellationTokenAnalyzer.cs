using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Reliability;

/// <summary>
///     Reports calls that could pass on an available cancellation token, but do not.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CancellationTokenAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.CancellationTokenNotPassed);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			if (start.Compilation.GetTypeByMetadataName("System.Threading.CancellationToken") is { } tokenType)
			{
				start.RegisterOperationAction(operation => AnalyzeInvocation(operation, tokenType),
					OperationKind.Invocation);
			}
		});
	}

	private static void AnalyzeInvocation(OperationAnalysisContext context, INamedTypeSymbol tokenType)
	{
		IInvocationOperation invocation = (IInvocationOperation)context.Operation;
		if (invocation.Syntax is not InvocationExpressionSyntax syntax ||
		    FindTokenParameter(invocation, syntax, context.ContainingSymbol, tokenType) is not { } parameter ||
		    invocation.IsInExpressionTree() ||
		    AvailableCancellationToken.Find(invocation.SemanticModel!, syntax, tokenType, context.CancellationToken)
			    is not { } token)
		{
			return;
		}

		// The position does not count the receiver of an extension method.
		bool isNextArgument = parameter.Ordinal == syntax.ArgumentList.Arguments.Count &&
		                      syntax.ArgumentList.Arguments.All(argument => argument.NameColon is null);
		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.CancellationTokenNotPassed,
			invocation.GetMemberLocation(),
			ImmutableDictionary<string, string?>.Empty
				.Add("Argument", isNextArgument ? token : $"{parameter.Name}: {token}"),
			token, invocation.TargetMethod.Name));
	}

	/// <summary>
	///     The parameter for the cancellation token that the call leaves out, either of the called method or of an
	///     overload.
	/// </summary>
	private static IParameterSymbol? FindTokenParameter(IInvocationOperation invocation,
		InvocationExpressionSyntax syntax, ISymbol caller, INamedTypeSymbol tokenType)
	{
		if (invocation.Arguments.Any(argument => argument.ArgumentKind is ArgumentKind.ParamArray ||
		                                         (argument.ArgumentKind is ArgumentKind.Explicit &&
		                                          (IsToken(argument.Parameter, tokenType) ||
		                                           // The method can get the token from its source.
		                                           argument.Parameter?.Type.Name is "CancellationTokenSource"))))
		{
			return null;
		}

		IMethodSymbol method = GetCalledMethod(invocation, syntax);
		return method.Parameters.FirstOrDefault(parameter => IsToken(parameter, tokenType)) ??
		       FindOverload(method, invocation.SemanticModel!, syntax.SpanStart, caller, tokenType)?.Parameters.Last();
	}

	/// <remarks>
	///     For a call like <c>value.Extension()</c>, the operation has the method with the receiver as first parameter.
	/// </remarks>
	private static IMethodSymbol GetCalledMethod(IInvocationOperation invocation, InvocationExpressionSyntax syntax)
		=> invocation.SemanticModel!.GetSymbolInfo(syntax).Symbol as IMethodSymbol ?? invocation.TargetMethod;

	private static IMethodSymbol? FindOverload(IMethodSymbol method, SemanticModel model, int position, ISymbol caller,
		INamedTypeSymbol tokenType)
	{
		for (INamedTypeSymbol? type = method.ContainingType; type is not null; type = type.BaseType)
		{
			foreach (IMethodSymbol candidate in type.GetMembers(method.Name).OfType<IMethodSymbol>())
			{
				if (GetComparableOverload(candidate, method) is { } overload &&
				    IsSameWithToken(overload, method, tokenType) &&
				    IsUsable(candidate, model, position, caller))
				{
					return overload;
				}
			}
		}

		return null;
	}

	private static bool IsUsable(IMethodSymbol candidate, SemanticModel model, int position, ISymbol caller)
		=> model.IsAccessible(position, candidate) &&
		   // The overload with the token often calls the one without it.
		   !SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, caller.OriginalDefinition) &&
		   !candidate.GetAttributes().Any(attribute => attribute.AttributeClass?.Name is "ObsoleteAttribute");

	/// <summary>
	///     The <paramref name="candidate" /> with the same receiver and type arguments as the
	///     <paramref name="method" />.
	/// </summary>
	private static IMethodSymbol? GetComparableOverload(IMethodSymbol candidate, IMethodSymbol method)
	{
		if (candidate.IsStatic != (method.IsStatic || method.ReducedFrom is not null) ||
		    candidate.Arity != (method.ReducedFrom ?? method).Arity)
		{
			return null;
		}

		IMethodSymbol? overload = method.ReceiverType is not null && method.ReducedFrom is not null
			? candidate.ReduceExtensionMethod(method.ReceiverType)
			: candidate;
		return overload is { IsGenericMethod: true, }
			? overload.ConstructedFrom.Construct(method.TypeArguments.ToArray())
			: overload;
	}

	private static bool IsSameWithToken(IMethodSymbol overload, IMethodSymbol method, INamedTypeSymbol tokenType)
		=> overload.Parameters.Length == method.Parameters.Length + 1 &&
		   IsToken(overload.Parameters.Last(), tokenType) &&
		   SymbolEqualityComparer.Default.Equals(overload.ReturnType, method.ReturnType) &&
		   overload.Parameters.Zip(method.Parameters, (first, second)
			   => first.RefKind == second.RefKind &&
			      SymbolEqualityComparer.Default.Equals(first.Type, second.Type)).All(isSame => isSame);

	private static bool IsToken(IParameterSymbol? parameter, INamedTypeSymbol tokenType)
		=> SymbolEqualityComparer.Default.Equals(parameter?.Type, tokenType);
}
