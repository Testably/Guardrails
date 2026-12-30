using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Testably.Guardrails.Maintainability;

/// <summary>
///     Reports types that are in a file with another name.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeInOtherFileAnalyzer : DiagnosticAnalyzer
{
	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.TypeInOtherFile);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterSyntaxNodeAction(AnalyzeType, SyntaxKind.ClassDeclaration, SyntaxKind.StructDeclaration,
			SyntaxKind.InterfaceDeclaration, SyntaxKind.EnumDeclaration, SyntaxKind.RecordDeclaration,
			SyntaxKind.RecordStructDeclaration);
	}

	private static void AnalyzeType(SyntaxNodeAnalysisContext context)
	{
		BaseTypeDeclarationSyntax type = (BaseTypeDeclarationSyntax)context.Node;
		if (type.Parent is not BaseTypeDeclarationSyntax &&
		    !type.Modifiers.Any(SyntaxKind.FileKeyword) &&
		    !string.Equals(type.Identifier.ValueText, GetTypeName(type.SyntaxTree.FilePath), StringComparison.Ordinal))
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.TypeInOtherFile,
				type.Identifier.GetLocation(), type.Identifier.ValueText));
		}
	}

	/// <summary>
	///     The name before the additions for a part, like <c>Order.Validation.cs</c>, or for the type parameters, like
	///     <c>Result{T}.cs</c>.
	/// </summary>
	private static string GetTypeName(string path)
		=> Path.GetFileName(path).Split('.', '{', '`')[0];
}
