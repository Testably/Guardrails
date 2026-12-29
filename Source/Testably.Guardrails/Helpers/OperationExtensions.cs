using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Testably.Guardrails.Helpers;

internal static class OperationExtensions
{
	/// <summary>
	///     Whether the <paramref name="operation" /> is part of an expression tree, which does not support all syntax.
	/// </summary>
	public static bool IsInExpressionTree(this IOperation operation)
	{
		for (IOperation? parent = operation.Parent; parent is not null; parent = parent.Parent)
		{
			if (parent is IAnonymousFunctionOperation { Parent: IConversionOperation { Type.Name: "Expression", }, })
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	///     The location of only the name of the used member, because a chain of calls can span many lines.
	/// </summary>
	public static Location GetMemberLocation(this IOperation operation)
	{
		SyntaxNode syntax = operation.Syntax is InvocationExpressionSyntax invocation
			? invocation.Expression
			: operation.Syntax;
		return syntax switch
		{
			MemberAccessExpressionSyntax memberAccess => memberAccess.Name.GetLocation(),
			MemberBindingExpressionSyntax memberBinding => memberBinding.Name.GetLocation(),
			_ => syntax.GetLocation(),
		};
	}
}
