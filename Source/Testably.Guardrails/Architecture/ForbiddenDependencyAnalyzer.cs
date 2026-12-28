using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Architecture;

/// <summary>
///     Reports using directives and named types from a namespace that the code must not depend on.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ForbiddenDependencyAnalyzer : DiagnosticAnalyzer
{
	private const string ForbiddenNamespacesKey = "guardrails.forbidden_namespaces";

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.ForbiddenDependency, DiagnosticDescriptors.InvalidConfiguration);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			ImmutableArray<DependencyRule> assemblyRules = GetForbiddenDependencies(start.Compilation.Assembly)
				.Select(attribute => ParseRule(attribute, out _))
				.OfType<DependencyRule>()
				.ToImmutableArray();
			start.RegisterSemanticModelAction(model => AnalyzeFile(model, assemblyRules));
			start.RegisterCompilationEndAction(AnalyzeConfiguration);
		});
	}

	private static void AnalyzeConfiguration(CompilationAnalysisContext context)
	{
		foreach (AttributeData attribute in GetForbiddenDependencies(context.Compilation.Assembly))
		{
			if (ParseRule(attribute, out string? problem) is null)
			{
				context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.InvalidConfiguration,
					attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation(),
					problem));
			}
		}

		IEnumerable<string> invalidPatterns = context.Compilation.SyntaxTrees
			.SelectMany(tree => GetForbiddenNamespaces(
				context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree)))
			.Distinct(StringComparer.Ordinal)
			.Where(pattern => pattern is "*" || NamespacePattern.TryParse(pattern) is null);
		foreach (string pattern in invalidPatterns)
		{
			context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.InvalidConfiguration,
				Location.None, GetInvalidPatternProblem(ForbiddenNamespacesKey, pattern)));
		}
	}

	private static IEnumerable<AttributeData> GetForbiddenDependencies(IAssemblySymbol assembly)
		=> assembly.GetAttributes()
			.Where(attribute => attribute.IsGuardrailsAttribute("ForbiddenDependencyAttribute"));

	private static DependencyRule? ParseRule(AttributeData attribute, out string? problem)
	{
		if (!attribute.TryGetNamedArgument("To", out object? value) || value is not string to)
		{
			problem = "'To' is missing";
			return null;
		}

		if (NamespacePattern.TryParse(to) is not { } toPattern)
		{
			problem = GetInvalidPatternProblem("To", to);
			return null;
		}

		string? from = attribute.TryGetNamedArgument("From", out value) ? value as string : "*";
		if (from is null)
		{
			// For example while typing. It must not turn into a rule for the whole project.
			problem = "'From' has no value";
			return null;
		}

		if (NamespacePattern.TryParse(from) is not { } fromPattern)
		{
			problem = GetInvalidPatternProblem("From", from);
			return null;
		}

		if (toPattern.Includes(fromPattern))
		{
			problem = $"'{to}' includes the restricted code itself, which can always use its own namespace";
			return null;
		}

		attribute.TryGetNamedArgument("Reason", out value);
		problem = null;
		return new DependencyRule(fromPattern, toPattern, value as string);
	}

	private static string GetInvalidPatternProblem(string name, string pattern)
		=> $"'{pattern}' in '{name}' is no namespace, which can only end with '.*' as wildcard";

	private static IEnumerable<string> GetForbiddenNamespaces(AnalyzerConfigOptions options)
		=> options.TryGetValue(ForbiddenNamespacesKey, out string? value)
			? value.Split(',')
				.Select(pattern => pattern.Trim())
				.Where(pattern => pattern.Length > 0)
			: [];

	private static void AnalyzeFile(SemanticModelAnalysisContext context,
		ImmutableArray<DependencyRule> assemblyRules)
	{
		SyntaxTree tree = context.SemanticModel.SyntaxTree;
		ImmutableArray<DependencyRule> rules = assemblyRules.AddRange(
			GetForbiddenNamespaces(context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree))
				.Select(NamespacePattern.TryParse)
				.OfType<NamespacePattern>()
				.Select(pattern => new DependencyRule(NamespacePattern.Any, pattern, reason: null)));
		if (rules.IsEmpty)
		{
			return;
		}

		new FileDependencies(context, rules).Analyze();
	}
}
