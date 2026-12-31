using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Testably.Guardrails.Helpers;

namespace Testably.Guardrails.Design;

/// <summary>
///     Reports constructors that access files or the network, or that start something.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class WorkInConstructorAnalyzer : DiagnosticAnalyzer
{
	private static readonly string[] FileSystemTypes =
	[
		"System.IO.File", "System.IO.Directory", "System.IO.FileInfo", "System.IO.DirectoryInfo",
	];

	private static readonly Dictionary<string, string[]> Calls = new(StringComparer.Ordinal)
	{
		["System.Diagnostics.Process"] = ["Start",],
		["System.IO.Ports.SerialPort"] = ["Open",],
		["System.Net.HttpListener"] = ["Start",],
		["System.Net.Sockets.Socket"] = ["Connect",],
		["System.Net.Sockets.TcpClient"] = ["Connect",],
		["System.Net.Sockets.TcpListener"] = ["Start",],
		["System.Threading.Tasks.Parallel"] = ["For", "ForEach", "ForEachAsync", "Invoke",],
		["System.Threading.Tasks.Task"] = ["Run", "Start", "Wait", "WaitAll",],
		["System.Threading.Tasks.ValueTask"] = [],
		["System.Threading.Thread"] = ["Join", "Sleep", "Start",],
		["System.Threading.ThreadPool"] = ["QueueUserWorkItem", "UnsafeQueueUserWorkItem",],
		["System.Timers.Timer"] = ["Start",],
		["System.Windows.Forms.Timer"] = ["Start",],
		["System.Windows.Threading.DispatcherTimer"] = ["Start",],
	};

	/// <inheritdoc />
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		ImmutableArray.Create(DiagnosticDescriptors.WorkInConstructor);

	/// <inheritdoc />
	public override void Initialize(AnalysisContext context)
	{
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
		context.EnableConcurrentExecution();

		context.RegisterCompilationStartAction(start =>
		{
			// Some test frameworks use the constructor to prepare the test.
			if (!start.Compilation.IsTestProject())
			{
				start.RegisterOperationAction(AnalyzeCall, OperationKind.Invocation);
				start.RegisterOperationAction(AnalyzeCreation, OperationKind.ObjectCreation);
			}
		});
	}

	private static void AnalyzeCall(OperationAnalysisContext context)
	{
		IInvocationOperation call = (IInvocationOperation)context.Operation;
		IMethodSymbol method = call.TargetMethod;
		if (RunsInConstructor(context) &&
		    (IsWork(method) || (method.Name is "CreateTimer" && HasStartTime(call.Arguments))))
		{
			Report(context, $"{method.ContainingType.Name}.{method.Name}");
		}
	}

	private static void AnalyzeCreation(OperationAnalysisContext context)
	{
		IObjectCreationOperation creation = (IObjectCreationOperation)context.Operation;
		if (RunsInConstructor(context) && IsWork(creation))
		{
			Report(context, $"new {creation.Type!.Name}");
		}
	}

	private static void Report(OperationAnalysisContext context, string work)
		=> context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.WorkInConstructor,
			context.Operation.GetMemberLocation(), work));

	/// <remarks>
	///     The code of a lambda or local function often runs later.
	/// </remarks>
	private static bool RunsInConstructor(OperationAnalysisContext context)
		=> context.ContainingSymbol is IMethodSymbol { MethodKind: MethodKind.Constructor, } &&
		   !context.Operation.Syntax.Ancestors()
			   .TakeWhile(ancestor => ancestor is not ConstructorDeclarationSyntax)
			   .Any(ancestor => ancestor is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);

	private static bool IsWork(IMethodSymbol method)
	{
		string type = GetFullName(method.ContainingType);
		if (FileSystemTypes.Contains(type))
		{
			return !IsQuery(method.Name);
		}

		return Calls.TryGetValue(type, out string[]? names)
			? names.Contains(method.Name)
			: IsTask(method.ReturnType) || OpensConnection(method);
	}

	private static bool IsWork(IObjectCreationOperation creation)
		=> GetFullName(creation.Type!) switch
		{
			"System.IO.FileStream" => true,
			"System.IO.StreamReader" or "System.IO.StreamWriter" or "System.Net.Sockets.TcpClient"
				=> creation.Constructor!.Parameters.FirstOrDefault()?.Type.SpecialType is SpecialType.System_String,
			"System.Threading.Timer" => HasStartTime(creation.Arguments),
			_ => false,
		};

	private static bool IsQuery(string name)
		=> name is "Exists" or "Refresh" or "ToString" || name.StartsWith("Get", StringComparison.Ordinal) ||
		   name.StartsWith("Enumerate", StringComparison.Ordinal);

	/// <remarks>
	///     A timer with an infinite time only starts later.
	/// </remarks>
	private static bool HasStartTime(ImmutableArray<IArgumentOperation> arguments)
		=> arguments.FirstOrDefault(argument => argument.Parameter?.Name is "dueTime") is { } argument &&
		   argument.Value.ConstantValue is not { HasValue: true, Value: -1 or -1L, } &&
		   argument.Value is not IMemberReferenceOperation { Member.Name: "InfiniteTimeSpan", };

	private static bool IsTask(ITypeSymbol type)
		=> GetFullName(type) is "System.Threading.Tasks.Task" or "System.Threading.Tasks.ValueTask";

	private static bool OpensConnection(IMethodSymbol method)
	{
		INamedTypeSymbol? type = method.Name is "Open" ? method.ContainingType : null;
		while (type is not null && GetFullName(type) is not "System.Data.Common.DbConnection")
		{
			type = type.BaseType;
		}

		return type is not null;
	}

	private static string GetFullName(ITypeSymbol type)
		=> $"{type.ContainingNamespace?.ToDisplayString()}.{type.Name}";
}
