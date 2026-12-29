using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Testably.Guardrails.Helpers;

internal static class OperationExtensions
{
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
