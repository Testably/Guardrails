using Microsoft.CodeAnalysis;

namespace Testably.Guardrails;

internal static class DiagnosticDescriptors
{
	private const string ArchitectureCategory = "Architecture";
	private const string ComplexityCategory = "Complexity";
	private const string ConfigurationCategory = "Configuration";
	private const string DesignCategory = "Design";
	private const string MaintainabilityCategory = "Maintainability";
	private const string ReliabilityCategory = "Reliability";
	private const string HelpLink = "https://github.com/Testably/Guardrails#";

	public static readonly DiagnosticDescriptor InvalidConfiguration = new(
		"GRD0001",
		"Invalid configuration of a rule",
		"The rule has no effect: {0}",
		ConfigurationCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A rule with an invalid configuration does not report anything.",
		HelpLink + "grd0001",
		WellKnownDiagnosticTags.CompilationEnd);

	public static readonly DiagnosticDescriptor CognitiveComplexity = new(
		"GRD1001",
		"Cognitive complexity is too high",
		"'{0}' has a cognitive complexity of {1}, which exceeds the maximum of {2}",
		ComplexityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Code with many nested branches is hard to understand. Extract methods or use guard clauses.",
		HelpLink + "grd1001");

	public static readonly DiagnosticDescriptor NestingDepth = new(
		"GRD1003",
		"Control flow is nested too deeply",
		"This '{0}' in '{1}' exceeds the maximum nesting depth of {2}",
		ComplexityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Deeply nested code is hard to follow. Return early with guard clauses or extract methods.",
		HelpLink + "grd1003");

	public static readonly DiagnosticDescriptor NestedConditional = new(
		"GRD1004",
		"Nested conditional expression",
		"Replace the nested conditional expression with 'if' statements or a 'switch'",
		ComplexityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"It is hard to see which condition a value of a nested conditional expression belongs to.",
		HelpLink + "grd1004");

	public static readonly DiagnosticDescriptor UnnamedCondition = new(
		"GRD1005",
		"Long condition without a name",
		"Give this condition a name, because its {0} parts exceed the maximum of {1}",
		ComplexityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"It is hard to see what a condition with many parts means.",
		HelpLink + "grd1005");

	public static readonly DiagnosticDescriptor TooManyParameters = new(
		"GRD2001",
		"Too many parameters",
		"'{0}' has {1} parameters, which exceeds the maximum of {2}",
		DesignCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A long parameter list is hard to call correctly. Group related parameters into a type.",
		HelpLink + "grd2001");

	public static readonly DiagnosticDescriptor WorkInConstructor = new(
		"GRD2002",
		"Constructor does more than set up the object",
		"Move '{0}' out of the constructor",
		DesignCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A constructor that accesses files or starts something is slow, hard to test, " +
		"and nobody can await or cancel it.",
		HelpLink + "grd2002");

	public static readonly DiagnosticDescriptor RestrictedMember = new(
		"GRD3001",
		"Restricted member",
		"'{0}' must not be used here",
		ArchitectureCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"The architecture rules of the project do not allow this member, " +
		"usually because there is a replacement for it.",
		HelpLink + "grd3001");

	public static readonly DiagnosticDescriptor SuppressionWithoutReason = new(
		"GRD4001",
		"Suppression without a reason",
		"Explain why {0} is suppressed",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Without a reason, nobody knows later whether the suppression is still needed.",
		HelpLink + "grd4001");

	public static readonly DiagnosticDescriptor EmptyCatch = new(
		"GRD4002",
		"Empty catch without a comment",
		"Handle the exception or explain in a comment why it can be ignored",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"An empty catch hides errors, so that the cause of a problem is hard to find.",
		HelpLink + "grd4002");

	public static readonly DiagnosticDescriptor UnnamedLiteral = new(
		"GRD4003",
		"Unnamed literal argument",
		"Write '{0}: {1}' to show what the argument means",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"The reader of a call cannot see what 'true', 'false' or 'null' stands for.",
		HelpLink + "grd4003");

	public static readonly DiagnosticDescriptor SeparatedOverload = new(
		"GRD4004",
		"Overload is separated from the others",
		"Move this next to the other overloads of '{0}'",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"It is easy to miss an overload that is not next to the others.",
		HelpLink + "grd4004");

	public static readonly DiagnosticDescriptor KeywordInComment = new(
		"GRD4005",
		"Keyword in an XML comment is not marked as one",
		"Use '<see langword=\"{0}\" />' for the keyword",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Tools can only highlight and link a keyword that is marked with 'langword'.",
		HelpLink + "grd4005");

	public static readonly DiagnosticDescriptor TypeInOtherFile = new(
		"GRD4006",
		"Type is not in a file with its name",
		"Move '{0}' into a file with its name",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A type is easy to find when its file has the same name.",
		HelpLink + "grd4006");

	public static readonly DiagnosticDescriptor ExplicitTypeInForeach = new(
		"GRD4007",
		"Explicit type in 'foreach'",
		"Use 'var' for '{0}', because an explicit type can hide a cast",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: false,
		"The compiler casts each element to an explicit type, which can lose data or throw an exception.",
		HelpLink + "grd4007");

	public static readonly DiagnosticDescriptor SeveralDeclarations = new(
		"GRD4008",
		"Several declarations in one statement",
		"Declare '{0}' in its own statement",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: false,
		"It is easy to miss a variable that is declared behind another one.",
		HelpLink + "grd4008");

	public static readonly DiagnosticDescriptor CommentOnMember = new(
		"GRD4009",
		"Comment on a type or member is no XML comment",
		"Write this comment as an XML comment",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: false,
		"Editors show an XML comment where the member is used, and it moves together with the member.",
		HelpLink + "grd4009");

	public static readonly DiagnosticDescriptor NullForgivingWithoutReason = new(
		"GRD4010",
		"Null-forgiving operator without a reason",
		"Explain in a comment why this is never 'null'",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: false,
		"The '!' turns off a warning, so nobody knows later whether it is still correct.",
		HelpLink + "grd4010");

	public static readonly DiagnosticDescriptor MissingAsyncSuffix = new(
		"GRD4011",
		"Name of an async method does not end in 'Async'",
		"Add the suffix 'Async' to the name of '{0}'",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: false,
		"The suffix shows the caller that the method must be awaited.",
		HelpLink + "grd4011");

	public static readonly DiagnosticDescriptor LineTooLong = new(
		"GRD4012",
		"Line is too long",
		"This line has {0} characters, the maximum is {1}",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A long line hides its end behind the edge of the editor and of the diff in a review.",
		HelpLink + "grd4012");

	public static readonly DiagnosticDescriptor MemberOutOfOrder = new(
		"GRD4013",
		"Member is not in the configured order",
		"Move '{0}' above '{1}'",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"The same order in each type makes it easier to find a member.",
		HelpLink + "grd4013");

	public static readonly DiagnosticDescriptor MagicValue = new(
		"GRD4014",
		"Magic value",
		"Give '{0}' a name, for example as a constant",
		MaintainabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"A name says what the value means, and a constant needs to be changed in only one place.",
		HelpLink + "grd4014");

	public static readonly DiagnosticDescriptor CultureDependentText = new(
		"GRD5001",
		"Text depends on the current culture",
		"The text of this '{0}' depends on the current culture",
		ReliabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"The same code creates different text on another machine. Format the value with an explicit culture.",
		HelpLink + "grd5001");

	public static readonly DiagnosticDescriptor AsyncVoid = new(
		"GRD5002",
		"Async void",
		"{0} is 'async void', so its caller can neither await it nor catch its exceptions",
		ReliabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"An exception in async void code ends the process. Return a task instead.",
		HelpLink + "grd5002");

	public static readonly DiagnosticDescriptor BlockingOnAsyncCode = new(
		"GRD5003",
		"Blocking on async code",
		"'{0}' blocks the thread until the task is completed",
		ReliabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Blocking on async code can cause a deadlock and occupies a thread. Use await instead.",
		HelpLink + "grd5003");

	public static readonly DiagnosticDescriptor CancellationTokenNotPassed = new(
		"GRD5004",
		"Cancellation token not passed on",
		"Pass '{0}' to '{1}'",
		ReliabilityCategory,
		DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		"Without the cancellation token, the call continues although nobody needs its result any more.",
		HelpLink + "grd5004");
}
