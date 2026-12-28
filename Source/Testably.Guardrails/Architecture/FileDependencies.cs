using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Architecture;

/// <summary>
///     Reports the dependencies of a single file that the <paramref name="rules" /> forbid.
/// </summary>
internal sealed class FileDependencies(SemanticModelAnalysisContext context, ImmutableArray<DependencyRule> rules)
{
	/// <remarks>
	///     Without the <c>@</c> of a namespace that is a keyword.
	/// </remarks>
	private static readonly SymbolDisplayFormat NamespaceFormat = new(
		typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

	/// <summary>
	///     The namespaces of the using directives in this file that are already reported.
	/// </summary>
	private readonly HashSet<string> _reportedUsings = new(StringComparer.Ordinal);

	/// <summary>
	///     The rules that can apply to this file by the namespace that they forbid.
	/// </summary>
	private readonly Dictionary<INamespaceSymbol, DependencyRule[]> _rulesByTarget =
		new(SymbolEqualityComparer.Default);

	private ImmutableArray<DependencyRule> _rules = rules;

	public void Analyze()
	{
		SyntaxNode root = context.SemanticModel.SyntaxTree.GetRoot(context.CancellationToken);
		// Binding every name is expensive, so it is skipped for files that no rule restricts.
		string[] namespaces = ["", ..GetDeclaredNamespaces(root),];
		_rules = _rules.RemoveAll(rule => !namespaces.Any(rule.Restricts));
		if (_rules.IsEmpty)
		{
			return;
		}

		foreach (SyntaxNode node in root.DescendantNodes(node => node is not UsingDirectiveSyntax))
		{
			switch (node)
			{
				case UsingDirectiveSyntax usingDirective:
					AnalyzeUsingDirective(usingDirective);
					break;
				case SimpleNameSyntax name:
					AnalyzeName(name);
					break;
			}
		}
	}

	private void AnalyzeUsingDirective(UsingDirectiveSyntax usingDirective)
	{
		string[] sources = GetNamespacesInScope(usingDirective);
		TypeSyntax target = usingDirective.NamespaceOrType;
		if (context.SemanticModel.GetSymbolInfo(target, context.CancellationToken).Symbol
		    is INamespaceSymbol @namespace)
		{
			Report(target, sources, @namespace, @namespace);
			return;
		}

		foreach (SimpleNameSyntax name in target.DescendantNodesAndSelf().OfType<SimpleNameSyntax>())
		{
			AnalyzeName(name, sources);
		}
	}

	private void AnalyzeName(SimpleNameSyntax name, string[]? sources = null)
	{
		// `var` binds to the inferred type, which the code does not name.
		if (name.IsVar)
		{
			return;
		}

		ISymbol? symbol = context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol;
		foreach (INamedTypeSymbol type in GetNamedTypes(name, symbol))
		{
			if (type.TypeKind is not TypeKind.Error &&
			    !IsQualifiedByContainingType(name, type) &&
			    Report(name, sources, type.ContainingNamespace, type))
			{
				return;
			}
		}
	}

	/// <summary>
	///     The types that the code depends on by using the <paramref name="name" />.
	/// </summary>
	private IEnumerable<INamedTypeSymbol> GetNamedTypes(SimpleNameSyntax name, ISymbol? symbol)
		=> symbol switch
		{
			// The type arguments of a generic name are names of their own, but those of an alias are not.
			INamedTypeSymbol type when name is GenericNameSyntax => [type,],
			ITypeSymbol type => GetTypesOfAlias(type),
			// The name of an attribute binds to its constructor.
			IMethodSymbol { MethodKind: MethodKind.Constructor, } constructor => [constructor.ContainingType,],
			// Only a using directive makes these members available. A global one is not reported here. For any other
			// one, each member would only repeat the report of the directive.
			{ ContainingType: not null, } when (IsExtensionMember(symbol) ||
			                                    (symbol.IsStatic && GetQualifier(name) is null)) &&
			                                   !IsReportedUsing(symbol.ContainingNamespace)
				=> [GetOutermostType(symbol.ContainingType),],
			_ => [],
		};

	/// <summary>
	///     An alias hides the types that it is constructed from, for example in <c>using Rows = List&lt;Row&gt;</c>.
	/// </summary>
	private static IEnumerable<INamedTypeSymbol> GetTypesOfAlias(ITypeSymbol type)
		=> type switch
		{
			IArrayTypeSymbol array => GetTypesOfAlias(array.ElementType),
			IPointerTypeSymbol pointer => GetTypesOfAlias(pointer.PointedAtType),
			INamedTypeSymbol namedType => namedType.TypeArguments.SelectMany(GetTypesOfAlias).Prepend(namedType),
			_ => [],
		};

	/// <remarks>
	///     The members of an <c>extension</c> block are contained in a type without a name.
	/// </remarks>
	private static bool IsExtensionMember(ISymbol symbol)
		=> symbol is IMethodSymbol { ReducedFrom: not null, } or
			{ ContainingType: { Name: "", IsAnonymousType: false, }, };

	private static INamedTypeSymbol GetOutermostType(INamedTypeSymbol type)
		=> type.ContainingType is null ? type : GetOutermostType(type.ContainingType);

	/// <summary>
	///     In <c>Outer.Inner</c> the name of the outer type is already reported.
	/// </summary>
	private bool IsQualifiedByContainingType(SimpleNameSyntax name, INamedTypeSymbol type)
		=> type.ContainingType is not null && GetQualifier(name) is { } qualifier &&
		   SymbolEqualityComparer.Default.Equals(type.ContainingType.OriginalDefinition,
			   context.SemanticModel.GetSymbolInfo(qualifier, context.CancellationToken).Symbol?.OriginalDefinition);

	private static ExpressionSyntax? GetQualifier(SimpleNameSyntax name)
		=> name.Parent switch
		{
			QualifiedNameSyntax qualifiedName when qualifiedName.Right == name => qualifiedName.Left,
			MemberAccessExpressionSyntax memberAccess when memberAccess.Name == name => memberAccess.Expression,
			_ => null,
		};

	private bool IsReportedUsing(INamespaceSymbol @namespace)
		=> _reportedUsings.Count > 0 && _reportedUsings.Contains(GetName(@namespace));

	private DependencyRule[] GetRules(INamespaceSymbol target)
	{
		if (!_rulesByTarget.TryGetValue(target, out DependencyRule[]? targetRules))
		{
			string name = GetName(target);
			targetRules = _rules.Where(rule => rule.Forbids(name)).ToArray();
			_rulesByTarget.Add(target, targetRules);
		}

		return targetRules;
	}

	private bool Report(SyntaxNode node, string[]? sources, INamespaceSymbol targetNamespace, ISymbol dependency)
	{
		DependencyRule[] targetRules = GetRules(targetNamespace);
		if (targetRules.Length == 0)
		{
			return false;
		}

		foreach (string source in sources ?? [GetNamespace(node),])
		{
			if (targetRules.FirstOrDefault(rule => rule.Restricts(source)) is not { } rule)
			{
				continue;
			}

			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ForbiddenDependency,
				node.GetLocation(),
				source.Length == 0 ? "<global namespace>" : source,
				dependency.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
				rule.Reason is null ? "" : ": " + rule.Reason));
			if (sources is not null)
			{
				_reportedUsings.Add(GetName(targetNamespace));
			}

			return true;
		}

		return false;
	}

	/// <summary>
	///     The namespaces of the code that can use the <paramref name="usingDirective" />.
	/// </summary>
	private string[] GetNamespacesInScope(UsingDirectiveSyntax usingDirective)
	{
		string[] namespaces = GetDeclaredNamespaces(usingDirective.Parent!).ToArray();
		return namespaces.Length == 0 ? [""] : namespaces;
	}

	private IEnumerable<string> GetDeclaredNamespaces(SyntaxNode scope)
		=> scope
			.DescendantNodesAndSelf(node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
			.OfType<BaseNamespaceDeclarationSyntax>()
			.Select(GetNamespace);

	private string GetNamespace(SyntaxNode node)
		=> node.FirstAncestorOrSelf<BaseNamespaceDeclarationSyntax>() is { } declaration &&
		   context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is INamespaceSymbol @namespace
			? GetName(@namespace)
			: "";

	private static string GetName(INamespaceSymbol @namespace)
		=> @namespace.IsGlobalNamespace ? "" : @namespace.ToDisplayString(NamespaceFormat);
}
