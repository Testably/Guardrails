using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Design;

/// <summary>
///     Reports methods and constructors with too many parameters.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TooManyParametersAnalyzer : DiagnosticAnalyzer
{
	private const int DefaultMaximum = 7;
	private const string MaximumKey = "dotnet_diagnostic.GRD2001.max_parameters";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.TooManyParameters);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
	}

	private static void AnalyzeMethod(SymbolAnalysisContext context)
	{
		IMethodSymbol method = (IMethodSymbol)context.Symbol;
		if (method.MethodKind is not (MethodKind.Ordinary or MethodKind.Constructor) ||
		    // The symbol action runs for both parts of a partial method, but only once for a partial constructor.
		    method is { MethodKind: MethodKind.Ordinary, PartialDefinitionPart: not null, } ||
		    method.Locations[0].SourceTree is not { } tree)
		{
			return;
		}

		int maximum = context.Options.GetLimit(tree, MaximumKey, DefaultMaximum);
		if (method.Parameters.Length <= maximum || IsSignaturePredetermined(method) ||
		    IsPositionalRecord(method, context.CancellationToken))
		{
			return;
		}

		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.TooManyParameters,
			method.Locations[0],
			method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat),
			method.Parameters.Length, maximum));
	}

	/// <summary>
	///     The base method, the interface or the native library decides about the parameters of the method.
	/// </summary>
	private static bool IsSignaturePredetermined(IMethodSymbol method)
		=> method.IsOverride || method.IsExtern ||
		   method.GetAttributes().Any(attribute => attribute.AttributeClass?.Name is "LibraryImportAttribute") ||
		   method.ContainingType.AllInterfaces
			   .SelectMany(@interface => @interface.GetMembers(method.Name))
			   .Any(member => SymbolEqualityComparer.Default.Equals(
				   method.ContainingType.FindImplementationForInterfaceMember(member), method));

	/// <summary>
	///     A positional record is the type that groups the parameters.
	/// </summary>
	private static bool IsPositionalRecord(IMethodSymbol method, CancellationToken cancellationToken)
		=> method.ContainingType.IsRecord &&
		   method.DeclaringSyntaxReferences
			   .Any(reference => reference.GetSyntax(cancellationToken) is RecordDeclarationSyntax);
}
