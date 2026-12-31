using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Reliability;

internal static class AvailableCancellationToken
{
	/// <summary>
	///     The expression for the cancellation token that the code at the <paramref name="node" /> can use.
	/// </summary>
	/// <remarks>
	///     The own token of the function comes first, then one that a parameter provides, then one of the type. A
	///     parameter of a primary constructor is a service of the type, so its token does not belong to the function.
	/// </remarks>
	public static string? Find(SemanticModel model, SyntaxNode node, INamedTypeSymbol tokenType,
		CancellationToken cancellationToken)
	{
		SyntaxNode? staticFunction = GetStaticFunction(node);
		ISymbol? member = GetMember(model.GetEnclosingSymbol(node.SpanStart, cancellationToken));
		bool hasInstance = staticFunction is null && member is IMethodSymbol { IsStatic: false, };
		ImmutableArray<ISymbol> symbols = model.LookupSymbols(node.SpanStart);
		List<ISymbol> variables = symbols
			.Where(symbol => symbol is IParameterSymbol or ILocalSymbol &&
			                 IsUsable(symbol, node, staticFunction, cancellationToken) &&
			                 (member?.IsStatic is false || !IsParameterOfPrimaryConstructor(symbol, cancellationToken)))
			.OrderByDescending(symbol => symbol.Locations[0].SourceSpan.Start)
			.ToList();

		return variables
			       .Where(symbol => IsToken(GetType(symbol), tokenType))
			       .Select(symbol => symbol.Name.EscapeKeyword())
			       .FirstOrDefault() ??
		       variables
			       .OfType<IParameterSymbol>()
			       .Where(parameter => !IsParameterOfPrimaryConstructor(parameter, cancellationToken))
			       .Select(parameter => GetTokenOf(parameter, model, node, tokenType))
			       .FirstOrDefault(expression => expression is not null) ??
		       symbols
			       .Where(symbol => IsFixedMember(symbol) && IsToken(GetType(symbol), tokenType) &&
			                        (symbol.IsStatic || hasInstance))
			       .Select(symbol => symbol.Name.EscapeKeyword())
			       .FirstOrDefault();
	}

	private static string? GetTokenOf(IParameterSymbol parameter, SemanticModel model, SyntaxNode node,
		INamedTypeSymbol tokenType)
		=> model.LookupSymbols(node.SpanStart, parameter.Type)
			.Where(symbol => symbol is IPropertySymbol { IsStatic: false, IsIndexer: false, } or
				                 IFieldSymbol { IsStatic: false, } &&
			                 IsToken(GetType(symbol), tokenType))
			.Select(symbol => $"{parameter.Name.EscapeKeyword()}.{symbol.Name.EscapeKeyword()}")
			.FirstOrDefault();

	private static bool IsUsable(ISymbol variable, SyntaxNode node, SyntaxNode? staticFunction,
		CancellationToken cancellationToken)
		=> variable.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) is { } declaration &&
		   declaration.SpanStart < node.SpanStart &&
		   // A variable is not usable in its own initializer.
		   !(variable is ILocalSymbol && declaration.Span.Contains(node.Span)) &&
		   !IsDeclaredWithoutToken(declaration) &&
		   (staticFunction is null || staticFunction.Span.Contains(declaration.Span)) &&
		   variable is not IParameterSymbol { RefKind: RefKind.Out, };

	/// <remarks>
	///     Such a variable often only records the token that another function gets.
	/// </remarks>
	private static bool IsDeclaredWithoutToken(SyntaxNode declaration)
		=> declaration is VariableDeclaratorSyntax variable &&
		   variable.Initializer?.Value is null or DefaultExpressionSyntax or
			   LiteralExpressionSyntax or
			   MemberAccessExpressionSyntax { Name.Identifier.ValueText: "None", };

	/// <remarks>
	///     A member that can change often has the token of another operation that is currently running.
	/// </remarks>
	private static bool IsFixedMember(ISymbol symbol)
		=> symbol is IFieldSymbol { IsReadOnly: true, } or
			IPropertySymbol { SetMethod: null or { IsInitOnly: true, }, };

	private static SyntaxNode? GetStaticFunction(SyntaxNode node)
		=> node.Ancestors().FirstOrDefault(ancestor => ancestor switch
		{
			AnonymousFunctionExpressionSyntax lambda => lambda.Modifiers.Any(SyntaxKind.StaticKeyword),
			LocalFunctionStatementSyntax function => function.Modifiers.Any(SyntaxKind.StaticKeyword),
			_ => false,
		});

	private static ISymbol? GetMember(ISymbol? symbol)
		=> symbol is IMethodSymbol { MethodKind: MethodKind.AnonymousFunction or MethodKind.LocalFunction, }
			? GetMember(symbol.ContainingSymbol)
			: symbol;

	private static bool IsParameterOfPrimaryConstructor(ISymbol symbol, CancellationToken cancellationToken)
		=> symbol.ContainingSymbol.DeclaringSyntaxReferences
			.Any(reference => reference.GetSyntax(cancellationToken) is TypeDeclarationSyntax);

	private static bool IsToken(ITypeSymbol? type, INamedTypeSymbol tokenType)
		=> SymbolEqualityComparer.Default.Equals(type, tokenType);

	private static ITypeSymbol? GetType(ISymbol symbol)
		=> symbol switch
		{
			IParameterSymbol parameter => parameter.Type,
			ILocalSymbol local => local.Type,
			IFieldSymbol field => field.Type,
			IPropertySymbol property => property.Type,
			_ => null,
		};
}
