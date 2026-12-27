using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Architecture;

/// <summary>
///     Reports using directives and named types from a namespace that the code must not depend on.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ForbiddenDependencyAnalyzer : DiagnosticAnalyzer
{
	private const string ForbiddenNamespacesKey = "guardrails.forbidden_namespaces";
	private static readonly NamespacePattern AnyNamespace = new("*");

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.ForbiddenDependency);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			ImmutableArray<DependencyRule> assemblyRules = GetAssemblyRules(start.Compilation.Assembly);
			start.RegisterSemanticModelAction(model => AnalyzeFile(model, assemblyRules));
		});
	}

	private static ImmutableArray<DependencyRule> GetAssemblyRules(IAssemblySymbol assembly)
	{
		ImmutableArray<DependencyRule>.Builder rules = ImmutableArray.CreateBuilder<DependencyRule>();
		foreach (AttributeData attribute in assembly.GetAttributes())
		{
			if (attribute.IsGuardrailsAttribute("ForbiddenDependencyAttribute") &&
			    GetArgument(attribute, "To") is { } to)
			{
				rules.Add(new DependencyRule(
					GetArgument(attribute, "From") is { } from ? new NamespacePattern(from) : AnyNamespace,
					new NamespacePattern(to),
					GetArgument(attribute, "Reason")));
			}
		}

		return rules.ToImmutable();
	}

	private static string? GetArgument(AttributeData attribute, string name)
		=> attribute.NamedArguments
			.FirstOrDefault(argument => string.Equals(argument.Key, name, StringComparison.Ordinal))
			.Value.Value as string;

	private static IEnumerable<DependencyRule> GetFileRules(AnalyzerConfigOptions options)
		=> options.TryGetValue(ForbiddenNamespacesKey, out string? value)
			? value.Split(',')
				.Select(pattern => pattern.Trim())
				.Where(pattern => pattern.Length > 0)
				.Select(pattern => new DependencyRule(AnyNamespace, new NamespacePattern(pattern), null))
			: [];

	private static void AnalyzeFile(SemanticModelAnalysisContext context,
		ImmutableArray<DependencyRule> assemblyRules)
	{
		SyntaxTree tree = context.SemanticModel.SyntaxTree;
		ImmutableArray<DependencyRule> rules = assemblyRules.AddRange(
			GetFileRules(context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree)));
		if (rules.IsEmpty)
		{
			return;
		}

		foreach (SyntaxNode node in tree.GetRoot(context.CancellationToken)
			         .DescendantNodes(node => node is not UsingDirectiveSyntax))
		{
			switch (node)
			{
				case UsingDirectiveSyntax usingDirective:
					AnalyzeUsingDirective(context, rules, usingDirective);
					break;
				case SimpleNameSyntax name:
					AnalyzeName(context, rules, name);
					break;
			}
		}
	}

	private static void AnalyzeUsingDirective(SemanticModelAnalysisContext context,
		ImmutableArray<DependencyRule> rules, UsingDirectiveSyntax usingDirective)
	{
		ISymbol? symbol = context.SemanticModel
			.GetSymbolInfo(usingDirective.NamespaceOrType, context.CancellationToken).Symbol;
		string? target = symbol switch
		{
			INamespaceSymbol @namespace => @namespace.ToDisplayString(),
			INamedTypeSymbol type => GetNamespace(type),
			_ => null,
		};
		if (target is null)
		{
			return;
		}

		foreach (string source in GetNamespacesInScope(usingDirective))
		{
			if (TryReport(context, rules, usingDirective.NamespaceOrType, source, target, symbol!))
			{
				return;
			}
		}
	}

	private static void AnalyzeName(SemanticModelAnalysisContext context,
		ImmutableArray<DependencyRule> rules, SimpleNameSyntax name)
	{
		// `var` binds to the inferred type, which the code does not name.
		if (name.IsVar)
		{
			return;
		}

		ISymbol? symbol = context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol;
		INamedTypeSymbol? type = symbol switch
		{
			INamedTypeSymbol namedType => namedType,
			// The name of an attribute binds to its constructor.
			IMethodSymbol { MethodKind: MethodKind.Constructor, } constructor => constructor.ContainingType,
			_ => null,
		};
		if (type is null or { TypeKind: TypeKind.Error, } || IsQualifiedByContainingType(name, type))
		{
			return;
		}

		TryReport(context, rules, name, GetNamespace(name), GetNamespace(type), type);
	}

	private static bool TryReport(SemanticModelAnalysisContext context, ImmutableArray<DependencyRule> rules,
		SyntaxNode node, string source, string target, ISymbol dependency)
	{
		DependencyRule? rule = rules.FirstOrDefault(rule => rule.Forbids(source, target));
		if (rule is null)
		{
			return false;
		}

		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ForbiddenDependency,
			node.GetLocation(),
			source.Length == 0 ? "<global namespace>" : source,
			dependency.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
			rule.Reason is null ? "" : ": " + rule.Reason));
		return true;
	}

	/// <summary>
	///     In <c>Outer.Inner</c> the name of the outer type is already reported.
	/// </summary>
	private static bool IsQualifiedByContainingType(SimpleNameSyntax name, INamedTypeSymbol type)
		=> type.ContainingType is not null && name.Parent switch
		{
			QualifiedNameSyntax qualifiedName => qualifiedName.Right == name,
			MemberAccessExpressionSyntax memberAccess => memberAccess.Name == name,
			_ => false,
		};

	/// <summary>
	///     The namespaces of the code that can use the <paramref name="usingDirective" />.
	/// </summary>
	private static IEnumerable<string> GetNamespacesInScope(UsingDirectiveSyntax usingDirective)
	{
		string[] namespaces = usingDirective.Parent!
			.DescendantNodesAndSelf(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
			.OfType<BaseNamespaceDeclarationSyntax>()
			.Select(declaration => GetNamespace(declaration.Name))
			.ToArray();
		return namespaces.Length == 0 ? [""] : namespaces;
	}

	private static string GetNamespace(SyntaxNode node)
		=> string.Join(".", node.Ancestors()
			.OfType<BaseNamespaceDeclarationSyntax>()
			.Select(declaration => declaration.Name.ToString())
			.Reverse());

	private static string GetNamespace(INamedTypeSymbol type)
		=> type.ContainingNamespace is { IsGlobalNamespace: false, } @namespace ? @namespace.ToDisplayString() : "";
}
