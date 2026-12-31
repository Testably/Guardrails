using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports types with members that are not in the configured order.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MemberOrderAnalyzer : DiagnosticAnalyzer
{
	private const string OrderKey = "dotnet_diagnostic.GRD4013.member_order";

	private static readonly string[] DefaultOrder =
	[
		"public_enum", "constant", "static_field", "readonly_field", "field", "constructor", "event", "property",
		"method", "dispose", "finalizer", "type",
	];

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.MemberOutOfOrder);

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
	///     Only the first member is reported, because the code fix sorts all of them.
	/// </remarks>
	private static void AnalyzeType(SyntaxNodeAnalysisContext context)
	{
		TypeDeclarationSyntax type = (TypeDeclarationSyntax)context.Node;
		SyntaxList<MemberDeclarationSyntax> members = type.Members;
		if (members.Count < 2 || HasFixedLayout(type))
		{
			return;
		}

		int[] positions = GetPositions(members, GetOrder(context));
		int misplaced = Enumerable.Range(1, members.Count - 1)
			.FirstOrDefault(index => positions[index] < positions[index - 1]);
		if (misplaced == 0)
		{
			return;
		}

		int successor = Array.FindIndex(positions, position => position > positions[misplaced]);
		SyntaxToken name = GetName(members[misplaced]);
		context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.MemberOutOfOrder, name.GetLocation(),
			ImmutableDictionary<string, string?>.Empty.Add("Order",
				string.Join(",", Enumerable.Range(0, members.Count)
					.OrderBy(index => positions[index])
					.Select(index => index.ToString(CultureInfo.InvariantCulture)))),
			name.ValueText, GetName(members[successor]).ValueText));
	}

	private static List<string> GetOrder(SyntaxNodeAnalysisContext context)
	{
		List<string> order = context.Options.GetList(context.Node.SyntaxTree, OrderKey).ToList();
		return order.Count > 0 ? order : DefaultOrder.ToList();
	}

	/// <remarks>
	///     The order of the fields decides about their place in memory.
	/// </remarks>
	private static bool HasFixedLayout(TypeDeclarationSyntax type)
		=> type.AttributeLists.SelectMany(list => list.Attributes)
			.Any(attribute => attribute.Name.ToString().Contains("StructLayout"));

	/// <summary>
	///     The position of each member in the <paramref name="order" />.
	/// </summary>
	/// <remarks>
	///     A member that is not part of the order stays behind the previous one.
	/// </remarks>
	private static int[] GetPositions(SyntaxList<MemberDeclarationSyntax> members, List<string> order)
	{
		int[] positions = new int[members.Count];
		for (int index = 0; index < members.Count; index++)
		{
			MemberDeclarationSyntax member = index + 1 < members.Count &&
			                                 IsBackingField(members[index], members[index + 1])
				? members[index + 1]
				: members[index];
			int position = order.IndexOf(GetKind(member));
			positions[index] = position < 0 && index > 0 ? positions[index - 1] : position;
		}

		return positions;
	}

	private static bool IsBackingField(MemberDeclarationSyntax member, MemberDeclarationSyntax next)
		=> member is FieldDeclarationSyntax { Declaration.Variables: { Count: 1, } variables, } &&
		   next is PropertyDeclarationSyntax property &&
		   property.DescendantNodes().OfType<IdentifierNameSyntax>().Any(name => string.Equals(
			   name.Identifier.ValueText, variables[0].Identifier.ValueText, StringComparison.Ordinal));

	private static string GetKind(MemberDeclarationSyntax member)
		=> member switch
		{
			FieldDeclarationSyntax => GetKindOfField(member.Modifiers),
			ConstructorDeclarationSyntax => "constructor",
			EventFieldDeclarationSyntax or EventDeclarationSyntax or DelegateDeclarationSyntax => "event",
			PropertyDeclarationSyntax or IndexerDeclarationSyntax => "property",
			MethodDeclarationSyntax { Identifier.ValueText: "Dispose" or "DisposeAsync" or "DisposeAsyncCore", }
				=> "dispose",
			MethodDeclarationSyntax or OperatorDeclarationSyntax or ConversionOperatorDeclarationSyntax => "method",
			DestructorDeclarationSyntax => "finalizer",
			EnumDeclarationSyntax when member.Modifiers.Any(SyntaxKind.PublicKeyword) => "public_enum",
			EnumDeclarationSyntax or ClassDeclarationSyntax or StructDeclarationSyntax or InterfaceDeclarationSyntax or
				RecordDeclarationSyntax => "type",
			_ => "",
		};

	private static string GetKindOfField(SyntaxTokenList modifiers)
	{
		if (modifiers.Any(SyntaxKind.ConstKeyword))
		{
			return "constant";
		}

		if (modifiers.Any(SyntaxKind.StaticKeyword))
		{
			return "static_field";
		}

		return modifiers.Any(SyntaxKind.ReadOnlyKeyword) ? "readonly_field" : "field";
	}

	private static SyntaxToken GetName(MemberDeclarationSyntax member)
		=> member switch
		{
			BaseFieldDeclarationSyntax field => field.Declaration.Variables[0].Identifier,
			ConstructorDeclarationSyntax constructor => constructor.Identifier,
			EventDeclarationSyntax @event => @event.Identifier,
			DelegateDeclarationSyntax @delegate => @delegate.Identifier,
			PropertyDeclarationSyntax property => property.Identifier,
			IndexerDeclarationSyntax indexer => indexer.ThisKeyword,
			MethodDeclarationSyntax method => method.Identifier,
			OperatorDeclarationSyntax @operator => @operator.OperatorToken,
			ConversionOperatorDeclarationSyntax conversion => conversion.ImplicitOrExplicitKeyword,
			DestructorDeclarationSyntax destructor => destructor.Identifier,
			BaseTypeDeclarationSyntax type => type.Identifier,
			_ => member.GetFirstToken(),
		};
}
