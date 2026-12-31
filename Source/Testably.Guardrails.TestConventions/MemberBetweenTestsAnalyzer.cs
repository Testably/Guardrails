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
///     Reports members that separate the tests of a class.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MemberBetweenTestsAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.MemberBetweenTests);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeClass, SyntaxKind.ClassDeclaration);
	}

	/// <remarks>
	///     Only the first member is reported, because the code fix moves all of them.
	/// </remarks>
	private static void AnalyzeClass(SyntaxNodeAnalysisContext context)
	{
		SyntaxList<MemberDeclarationSyntax> members = ((ClassDeclarationSyntax)context.Node).Members;
		List<int> tests = Enumerable.Range(0, members.Count)
			.Where(index => members[index] is MethodDeclarationSyntax method &&
			                context.SemanticModel.GetDeclaredSymbol(method, context.CancellationToken)
			                    ?.IsTest() == true)
			.ToList();
		if (tests.Count == 0 || tests[tests.Count - 1] - tests[0] == tests.Count - 1)
		{
			return;
		}

		List<int> others = Enumerable.Range(tests[0], tests[tests.Count - 1] - tests[0]).Except(tests).ToList();
		IEnumerable<int> order = Enumerable.Range(0, tests[0])
			.Concat(tests)
			.Concat(others)
			.Concat(Enumerable.Range(tests[tests.Count - 1] + 1, members.Count - tests[tests.Count - 1] - 1));
		SyntaxToken name = GetName(members[others[0]]);
		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.MemberBetweenTests, name.GetLocation(),
			ImmutableDictionary<string, string?>.Empty.Add("Order",
				string.Join(",", order.Select(index => index.ToString(CultureInfo.InvariantCulture)))),
			name.ValueText));
	}

	private static SyntaxToken GetName(MemberDeclarationSyntax member)
		=> member switch
		{
			MethodDeclarationSyntax method => method.Identifier,
			PropertyDeclarationSyntax property => property.Identifier,
			BaseTypeDeclarationSyntax type => type.Identifier,
			BaseFieldDeclarationSyntax field => field.Declaration.Variables[0].Identifier,
			_ => member.GetFirstToken(),
		};
}
