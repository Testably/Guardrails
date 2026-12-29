using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports test classes that could be sealed.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnsealedTestClassAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.UnsealedTestClass);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			// Reporting at the end of the compilation would be simpler, but the editor offers no code fix for that.
			Lazy<HashSet<INamedTypeSymbol>> baseTypes = new(() => GetBaseTypes(start.Compilation.Assembly));
			start.RegisterSymbolAction(symbol => AnalyzeType(symbol, baseTypes), SymbolKind.NamedType);
		});
	}

	private static void AnalyzeType(SymbolAnalysisContext context, Lazy<HashSet<INamedTypeSymbol>> baseTypes)
	{
		INamedTypeSymbol type = (INamedTypeSymbol)context.Symbol;
		if (type is { IsSealed: false, IsAbstract: false, IsStatic: false, } &&
		    type.IsTestClass() &&
		    // A sealed class cannot declare new virtual members.
		    !type.GetMembers().Any(member => member is { IsVirtual: true, IsImplicitlyDeclared: false, }) &&
		    !baseTypes.Value.Contains(type))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.UnsealedTestClass, type.Locations[0],
				type.Name));
		}
	}

	private static HashSet<INamedTypeSymbol> GetBaseTypes(IAssemblySymbol assembly)
	{
		HashSet<INamedTypeSymbol> baseTypes = new(SymbolEqualityComparer.Default);
		Stack<INamespaceOrTypeSymbol> pending = new();
		pending.Push(assembly.GlobalNamespace);
		while (pending.Count > 0)
		{
			INamespaceOrTypeSymbol current = pending.Pop();
			if (current is INamedTypeSymbol { BaseType: { } baseType, })
			{
				baseTypes.Add(baseType.OriginalDefinition);
			}

			foreach (INamespaceOrTypeSymbol member in current.GetMembers().OfType<INamespaceOrTypeSymbol>())
			{
				pending.Push(member);
			}
		}

		return baseTypes;
	}
}
