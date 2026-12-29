using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports overloads that are separated by other members.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SeparatedOverloadAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.SeparatedOverload);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeType,
			SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration, SyntaxKind.InterfaceDeclaration,
			SyntaxKind.RecordDeclaration, SyntaxKind.RecordStructDeclaration);
	}

	/// <remarks>
	///     Members with the same name in a row are one block, even when they differ in their accessibility.
	/// </remarks>
	private static void AnalyzeType(SyntaxNodeAnalysisContext context)
	{
		Dictionary<string, int> lastIndexes = new();
		SyntaxList<MemberDeclarationSyntax> members = ((TypeDeclarationSyntax)context.Node).Members;
		int firstIndexOfBlock = 0;
		for (int index = 0; index < members.Count; index++)
		{
			SyntaxToken name = GetName(members[index]);
			if (index > 0 &&
			    !string.Equals(name.ValueText, GetName(members[index - 1]).ValueText, StringComparison.Ordinal))
			{
				firstIndexOfBlock = index;
			}

			if (GetOverloadKey(members[index], name) is not { } key)
			{
				continue;
			}

			if (lastIndexes.TryGetValue(key, out int lastIndex) && lastIndex < firstIndexOfBlock)
			{
				context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.SeparatedOverload,
					name.GetLocation(),
					ImmutableDictionary<string, string?>.Empty
						.Add("Previous", members[lastIndex].SpanStart.ToString(CultureInfo.InvariantCulture)),
					name.ValueText));
			}

			lastIndexes[key] = index;
		}
	}

	/// <summary>
	///     Members with the same key belong together.
	/// </summary>
	/// <remarks>
	///     Many layouts order the members by accessibility and separate the static ones, so these are part of the key.
	/// </remarks>
	private static string? GetOverloadKey(MemberDeclarationSyntax member, SyntaxToken name)
		=> member is ConstructorDeclarationSyntax or MethodDeclarationSyntax { ExplicitInterfaceSpecifier: null, }
			? $"{GetAccessibility(member)} {member.Modifiers.Any(SyntaxKind.StaticKeyword)} {name.ValueText}"
			: null;

	private static string GetAccessibility(MemberDeclarationSyntax member)
	{
		string accessibility = string.Join(" ", member.Modifiers
			.Where(modifier => modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.InternalKeyword or
				SyntaxKind.ProtectedKeyword or SyntaxKind.PrivateKeyword)
			.Select(modifier => modifier.ValueText)
			.OrderBy(modifier => modifier, StringComparer.Ordinal));
		if (accessibility.Length > 0)
		{
			return accessibility;
		}

		return member.Parent is InterfaceDeclarationSyntax ? "public" : "private";
	}

	private static SyntaxToken GetName(MemberDeclarationSyntax member)
		=> member switch
		{
			MethodDeclarationSyntax method => method.Identifier,
			ConstructorDeclarationSyntax constructor => constructor.Identifier,
			_ => default,
		};
}
