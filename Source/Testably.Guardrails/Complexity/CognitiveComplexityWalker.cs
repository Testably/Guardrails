using System;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Testably.Guardrails.Complexity;

/// <summary>
///     Calculates the cognitive complexity of a single member.
/// </summary>
/// <remarks>
///     The <see cref="SemanticModel" /> is only used to confirm a recursion, after the name already matches.
/// </remarks>
internal sealed class CognitiveComplexityWalker(ISymbol member, SemanticModel semanticModel) : CSharpSyntaxWalker
{
	private bool _isRecursive;
	private int _nestingLevel;

	public int Complexity { get; private set; }

	public override void VisitIfStatement(IfStatementSyntax node)
	{
		AddNestedIncrement();
		VisitIfBranches(node);
	}

	public override void VisitSwitchStatement(SwitchStatementSyntax node)
	{
		AddNestedIncrement();
		Visit(node.Expression);
		foreach (SwitchSectionSyntax section in node.Sections)
		{
			VisitNested(section);
		}
	}

	public override void VisitSwitchExpression(SwitchExpressionSyntax node)
	{
		AddNestedIncrement();
		Visit(node.GoverningExpression);
		foreach (SwitchExpressionArmSyntax arm in node.Arms)
		{
			VisitNested(arm);
		}
	}

	public override void VisitForStatement(ForStatementSyntax node)
	{
		AddNestedIncrement();
		Visit(node.Declaration);
		VisitAll(node.Initializers);
		Visit(node.Condition);
		VisitAll(node.Incrementors);
		VisitNested(node.Statement);
	}

	public override void VisitForEachStatement(ForEachStatementSyntax node)
		=> VisitForEach(node);

	public override void VisitForEachVariableStatement(ForEachVariableStatementSyntax node)
		=> VisitForEach(node);

	public override void VisitWhileStatement(WhileStatementSyntax node)
	{
		AddNestedIncrement();
		Visit(node.Condition);
		VisitNested(node.Statement);
	}

	public override void VisitDoStatement(DoStatementSyntax node)
	{
		AddNestedIncrement();
		VisitNested(node.Statement);
		Visit(node.Condition);
	}

	public override void VisitCatchClause(CatchClauseSyntax node)
	{
		AddNestedIncrement();
		Visit(node.Filter);
		VisitNested(node.Block);
	}

	public override void VisitConditionalExpression(ConditionalExpressionSyntax node)
	{
		AddNestedIncrement();
		Visit(node.Condition);
		VisitNested(node.WhenTrue);
		VisitNested(node.WhenFalse);
	}

	public override void VisitBinaryExpression(BinaryExpressionSyntax node)
	{
		if (node.Kind() is SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression &&
		    !ContinuesSequence(node))
		{
			Complexity++;
		}

		base.VisitBinaryExpression(node);
	}

	public override void VisitInvocationExpression(InvocationExpressionSyntax node)
	{
		if (!_isRecursive && IsRecursion(node))
		{
			_isRecursive = true;
			Complexity++;
		}

		base.VisitInvocationExpression(node);
	}

	public override void VisitSimpleLambdaExpression(SimpleLambdaExpressionSyntax node)
		=> VisitNested(node.Body);

	public override void VisitParenthesizedLambdaExpression(ParenthesizedLambdaExpressionSyntax node)
		=> VisitNested(node.Body);

	public override void VisitAnonymousMethodExpression(AnonymousMethodExpressionSyntax node)
		=> VisitNested(node.Block);

	public override void VisitLocalFunctionStatement(LocalFunctionStatementSyntax node)
		=> VisitNested((SyntaxNode?)node.Body ?? node.ExpressionBody);

	private void VisitForEach(CommonForEachStatementSyntax node)
	{
		AddNestedIncrement();
		Visit(node.Expression);
		VisitNested(node.Statement);
	}

	/// <remarks>
	///     A loop, because a recursion would not be protected against a stack overflow.
	/// </remarks>
	private void VisitIfBranches(IfStatementSyntax node)
	{
		IfStatementSyntax? branch = node;
		while (branch is not null)
		{
			Visit(branch.Condition);
			VisitNested(branch.Statement);
			if (branch.Else is null)
			{
				return;
			}

			Complexity++;
			StatementSyntax elseStatement = branch.Else.Statement;
			branch = elseStatement as IfStatementSyntax;
			if (branch is null)
			{
				VisitNested(elseStatement);
			}
		}
	}

	private void VisitAll<T>(SeparatedSyntaxList<T> nodes)
		where T : SyntaxNode
	{
		foreach (T node in nodes)
		{
			Visit(node);
		}
	}

	private void VisitNested(SyntaxNode? node)
	{
		_nestingLevel++;
		Visit(node);
		_nestingLevel--;
	}

	private void AddNestedIncrement()
		=> Complexity += 1 + _nestingLevel;

	private static bool ContinuesSequence(BinaryExpressionSyntax node)
	{
		SyntaxNode? parent = node.Parent;
		while (parent is ParenthesizedExpressionSyntax)
		{
			parent = parent.Parent;
		}

		return parent.IsKind(node.Kind());
	}

	private bool IsRecursion(InvocationExpressionSyntax node)
	{
		SimpleNameSyntax? name = node.Expression switch
		{
			SimpleNameSyntax simpleName => simpleName,
			MemberAccessExpressionSyntax memberAccess => memberAccess.Name,
			MemberBindingExpressionSyntax memberBinding => memberBinding.Name,
			_ => null,
		};
		if (!string.Equals(name?.Identifier.ValueText, member.Name, StringComparison.Ordinal) ||
		    semanticModel.GetSymbolInfo(node).Symbol is not IMethodSymbol target)
		{
			return false;
		}

		return SymbolEqualityComparer.Default.Equals(
			GetDefinition(target.ReducedFrom ?? target), GetDefinition(member));
	}

	/// <remarks>
	///     A call binds to the definition of a partial method, but the code belongs to its implementation.
	/// </remarks>
	private static ISymbol GetDefinition(ISymbol symbol)
		=> (symbol.OriginalDefinition as IMethodSymbol)?.PartialDefinitionPart ?? symbol.OriginalDefinition;
}
