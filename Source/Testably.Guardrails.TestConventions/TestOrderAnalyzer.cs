using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.TestConventions.Helpers;

namespace Testably.Guardrails.TestConventions;

/// <summary>
///     Reports test classes in which the tests are not in alphabetical order.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TestOrderAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.TestOrder);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration);
	}

	/// <remarks>
	///     Only the first test is reported, because the code fix sorts the whole class.
	/// </remarks>
	private static void AnalyzeClass(SyntaxNodeAnalysisContext context)
	{
		SyntaxList<MemberDeclarationSyntax> members = ((ClassDeclarationSyntax)context.Node).Members;
		int[] order = Enumerable.Range(0, members.Count).ToArray();
		int? firstMoved = null;
		foreach (List<int> group in GetGroups(context, members))
		{
			// The sorting is stable, so overloads keep their order.
			int[] sorted = group
				.OrderBy(index => GetSortKey(members[index]), StringComparer.OrdinalIgnoreCase)
				.ToArray();
			for (int position = 0; position < sorted.Length; position++)
			{
				order[group[position]] = sorted[position];
				if (firstMoved is null && group[position] != sorted[position])
				{
					firstMoved = group[position];
				}
			}
		}

		if (firstMoved is { } index)
		{
			SyntaxToken next = ((MethodDeclarationSyntax)members[order[index]]).Identifier;
			SyntaxToken current = ((MethodDeclarationSyntax)members[index]).Identifier;
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.TestOrder, next.GetLocation(),
				ImmutableDictionary<string, string?>.Empty.Add("Order",
					string.Join(",", order.Select(value => value.ToString(CultureInfo.InvariantCulture)))),
				next.ValueText, current.ValueText));
		}
	}

	/// <summary>
	///     The indexes of the tests. A directive like <c>#if</c> or <c>#region</c> starts a new group, because it
	///     applies to the tests behind it.
	/// </summary>
	private static List<List<int>> GetGroups(SyntaxNodeAnalysisContext context,
		SyntaxList<MemberDeclarationSyntax> members)
	{
		List<List<int>> groups = new() { new List<int>(), };
		for (int index = 0; index < members.Count; index++)
		{
			if (members[index].GetLeadingTrivia().Any(trivia => trivia.IsDirective))
			{
				groups.Add(new List<int>());
			}

			if (members[index] is MethodDeclarationSyntax method &&
			    context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)?.IsTest() == true)
			{
				groups[groups.Count - 1].Add(index);
			}
		}

		return groups;
	}

	/// <remarks>
	///     The underscore separates words, so <c>WhenA_ShouldFail</c> is before <c>WhenAb_ShouldFail</c>.
	/// </remarks>
	private static string GetSortKey(MemberDeclarationSyntax test)
		=> ((MethodDeclarationSyntax)test).Identifier.ValueText.Replace('_', ' ');
}
