using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Helpers;

internal static class CodeBlockExtensions
{
	/// <summary>
	///     Visits the code of the code block that belongs to its owner.
	/// </summary>
	/// <returns><see langword="false" /> if the code is nested too deeply to visit all of it.</returns>
	public static bool TryVisit(this CSharpSyntaxWalker walker, CodeBlockAnalysisContext context)
	{
		try
		{
			foreach (SyntaxNode node in GetOwnCode(context.CodeBlock, context.OwningSymbol))
			{
				walker.Visit(node);
			}

			return true;
		}
		catch (InsufficientExecutionStackException)
		{
			// For example the concatenation of thousands of strings. It must not fail the analysis of other members.
			return false;
		}
	}

	/// <remarks>
	///     Attributes and initializers also raise a code block for the whole declaration, although its members have
	///     code blocks of their own.
	/// </remarks>
	private static IEnumerable<SyntaxNode> GetOwnCode(SyntaxNode codeBlock, ISymbol owner)
		=> codeBlock switch
		{
			CompilationUnitSyntax compilationUnit => owner is IMethodSymbol
				? compilationUnit.Members.OfType<GlobalStatementSyntax>()
				: [],
			BaseTypeDeclarationSyntax type => owner is IMethodSymbol && type.BaseList is not null
				? type.BaseList.Types.OfType<PrimaryConstructorBaseTypeSyntax>()
				: [],
			PropertyDeclarationSyntax property => property.Initializer is not null ? [property.Initializer,] : [],
			BasePropertyDeclarationSyntax => [],
			_ => [codeBlock,],
		};
}
