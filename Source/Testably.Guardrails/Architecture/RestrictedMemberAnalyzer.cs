using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Architecture;

/// <summary>
///     Reports the use of members that the configuration does not allow.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RestrictedMemberAnalyzer : DiagnosticAnalyzer
{
	private const string RestrictedMembersKey = "guardrails.restricted_members";

	private static readonly SymbolDisplayFormat TypeFormat = new(
		typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.RestrictedMember, DiagnosticDescriptors.InvalidConfiguration);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			Dictionary<SyntaxTree, HashSet<string>> restrictedMembers = new();
			foreach (SyntaxTree tree in start.Compilation.SyntaxTrees)
			{
				HashSet<string> members = new(start.Options.GetList(tree, RestrictedMembersKey),
					StringComparer.Ordinal);
				if (members.Count > 0)
				{
					restrictedMembers.Add(tree, members);
				}
			}

			if (restrictedMembers.Count == 0)
			{
				return;
			}

			start.RegisterOperationAction(operation => AnalyzeOperation(operation, restrictedMembers),
				OperationKind.Invocation, OperationKind.PropertyReference, OperationKind.FieldReference,
				OperationKind.MethodReference, OperationKind.EventReference);
			start.RegisterCompilationEndAction(end => AnalyzeConfiguration(end, restrictedMembers.Values));
		});
	}

	private static void AnalyzeOperation(OperationAnalysisContext context,
		Dictionary<SyntaxTree, HashSet<string>> restrictedMembers)
	{
		if (!restrictedMembers.TryGetValue(context.Operation.Syntax.SyntaxTree, out HashSet<string>? members) ||
		    context.Operation.Parent is INameOfOperation)
		{
			return;
		}

		ISymbol member = context.Operation is IInvocationOperation invocation
			? invocation.TargetMethod
			: ((IMemberReferenceOperation)context.Operation).Member;
		INamedTypeSymbol type = GetNamedContainingType(member);
		if (members.Contains($"{type.ToDisplayString(TypeFormat)}.{member.Name}"))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.RestrictedMember,
				context.Operation.GetMemberLocation(),
				$"{type.Name}.{member.Name}"));
		}
	}

	/// <remarks>
	///     The members of an <c>extension</c> block are contained in a type without a name.
	/// </remarks>
	private static INamedTypeSymbol GetNamedContainingType(ISymbol member)
		=> member.ContainingType is { Name: "", ContainingType: { } outerType, }
			? outerType
			: member.ContainingType;

	private static void AnalyzeConfiguration(CompilationAnalysisContext context,
		IEnumerable<HashSet<string>> restrictedMembers)
	{
		foreach (string member in restrictedMembers
			         .SelectMany(members => members)
			         .Distinct(StringComparer.Ordinal)
			         .Where(member => !IsFullName(member)))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.InvalidConfiguration, Location.None,
				$"'{member}' in '{RestrictedMembersKey}' is no full name of a member, like 'System.DateTime.Now'"));
		}
	}

	private static bool IsFullName(string member)
	{
		string[] parts = member.Split('.');
		return parts.Length > 1 && parts.All(SyntaxFacts.IsValidIdentifier);
	}
}
