# Testably.Guardrails

[![Nuget](https://img.shields.io/nuget/v/Testably.Guardrails)](https://www.nuget.org/packages/Testably.Guardrails)
[![Build](https://github.com/Testably/Guardrails/actions/workflows/build.yml/badge.svg)](https://github.com/Testably/Guardrails/actions/workflows/build.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=Testably_Guardrails&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=Testably_Guardrails)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Testably_Guardrails&metric=coverage)](https://sonarcloud.io/summary/overall?id=Testably_Guardrails)

Roslyn analyzers that enforce architecture and code-quality rules at compile time.

> This project is a prototype. Rules and options can still change.

## Installation

```shell
dotnet add package Testably.Guardrails
```

Add `--prerelease` as long as there is no stable version. The package needs the .NET 8 SDK or Visual Studio 2022 17.8 or later.

The command marks the package as a development dependency. When you add the reference by hand, set `PrivateAssets="all"`, so that the rules do not apply to the projects that use yours:

```xml
<PackageReference Include="Testably.Guardrails" Version="..." PrivateAssets="all" />
```

## Rules

The rules are warnings by default, except for those that are marked as off. Change the severity and the limits in the `.editorconfig`.

| Rule | Reports | Option | Default | Code fix |
|------|---------|--------|---------|----------|
| [GRD0001](#grd0001) | Configuration without effect | | | |
| [GRD1001](#grd1001) | Members with a high cognitive complexity | `max_cognitive_complexity` | 15 | |
| [GRD1003](#grd1003) | Control flow that is nested too deeply | `max_nesting_depth` | 4 | |
| [GRD1004](#grd1004) | Conditional expressions that are nested in another one | | | ✔ |
| [GRD1005](#grd1005) | Long conditions without a name | `max_condition_parts` | 4 | |
| [GRD2001](#grd2001) | Methods and constructors with too many parameters | `max_parameters` | 7 | |
| [GRD2002](#grd2002) | Constructors that access files or the network, or start something | | | |
| [GRD3001](#grd3001) | Members that must not be used | `guardrails.restricted_members` | | |
| [GRD4001](#grd4001) | Suppressed warnings without a reason | | | |
| [GRD4002](#grd4002) | Exceptions that are ignored without a comment | | | |
| [GRD4003](#grd4003) | `true`, `false` and `null` as arguments without a name | | | ✔ |
| [GRD4004](#grd4004) | Overloads that are not next to each other | | | ✔ |
| [GRD4005](#grd4005) | Keywords in XML comments without `langword` | | | ✔ |
| [GRD4006](#grd4006) | Types that are not in a file with their name | | | |
| [GRD4007](#grd4007) | `foreach` loops without `var` (off by default) | | | ✔ |
| [GRD4008](#grd4008) | Statements with several declarations (off by default) | | | ✔ |
| [GRD4009](#grd4009) | Types and members with a normal comment (off by default) | | | ✔ |
| [GRD4010](#grd4010) | `!` operators without a reason (off by default) | | | |
| [GRD4011](#grd4011) | Async methods without the suffix `Async` (off by default) | | | |
| [GRD4012](#grd4012) | Lines that are too long | `max_line_length` | 120 | |
| [GRD4013](#grd4013) | Types with members in the wrong order | `member_order` | see below | ✔ |
| [GRD4014](#grd4014) | Numbers and strings in logic without a name | `allowed_numbers`, `report_strings` | -1, 0, 1, 2, `true` | |
| [GRD5001](#grd5001) | Text that depends on the current culture | `report_integers` | `false` | ✔ |
| [GRD5002](#grd5002) | Methods and lambdas that are `async void` | | | ✔ |
| [GRD5003](#grd5003) | Code that blocks until a task is completed | | | ✔ |
| [GRD5004](#grd5004) | Calls that do not pass on an available cancellation token | | | ✔ |

### GRD0001

A member for [GRD3001](#grd3001) is written incorrectly, so the rule can never report it. The build reports it, but the editor does not while you type.

### GRD1001

The cognitive complexity of a member is too high. Every branch, loop, `catch`, conditional expression, `switch`, recursion and sequence of the same logical operator adds one. Branches, loops, `catch`, conditional expressions and `switch` add one more for each level they are nested in, where lambdas and local functions count as a level. The recursion of a local function does not count.

```ini
[*.cs]
dotnet_diagnostic.GRD1001.severity = warning
dotnet_diagnostic.GRD1001.max_cognitive_complexity = 15
```

Use `[AllowComplexity]` for an exception. On a type it applies to each member, and the attribute on a member takes precedence. It has no effect on a local function, which counts towards its member. Set the limit for the file in the `.editorconfig` to allow complex top-level statements.

### GRD1003

An `if`, `switch`, `try` or loop is nested too deeply. Return early with guard clauses or extract a method. An `else if` does not add a level.

```ini
[*.cs]
dotnet_diagnostic.GRD1003.max_nesting_depth = 4
```

### GRD1004

A conditional expression (`a ? b : c`) is nested in another one. Use `if` statements or a `switch`, or extract a method. The rule also reports a chain like `a ? 1 : b ? 2 : 3`, but only once, no matter how long it is. A conditional expression in a lambda is not nested in the one around the lambda.

A chain is allowed when each condition starts a new line, because it then reads from top to bottom:

```csharp
string size = count < 10 ? "small"
    : count < 100 ? "medium"
    : "large";
```

The value can also be on a line of its own. The code fix writes a chain like the one above. It is not available when the nested expression is in another place, or when the chain contains a comment.

### GRD1005

A condition consists of too many parts that are connected with `&&` or `||`. Write it into a variable or a method with a name that says what it means:

```csharp
bool isPreferredMember = member.Years > 5 && member.Purchases > 100 && !member.IsBlocked && member.HasNewsletter && !member.IsTest;
if (isPreferredMember)
```

The rule does not report a condition that already has a name, because it is assigned to a variable or property, or because a method or property returns it. The parts of a pattern like `is > 1 and < 5` do not count.

```ini
[*.cs]
dotnet_diagnostic.GRD1005.max_condition_parts = 4
```

### GRD2001

A method or constructor has too many parameters. Group related parameters into a type. Positional records are not reported, because they are such a type. Overrides, interface implementations and `extern` or `[LibraryImport]` methods are not reported, because their signature is given.

```ini
[*.cs]
dotnet_diagnostic.GRD2001.max_parameters = 7
```

### GRD2002

A constructor should only set up the object. Move other work into a method that the caller can await, like `StartAsync`, or into a factory method. The rule reports a constructor that directly:

- reads or changes files or directories
- opens a connection, for example to a database
- starts a timer, a thread, a process or a task, which includes each call of a method that returns a `Task`
- blocks the thread, for example with `Thread.Sleep`

The rule does not see work in another method that the constructor calls. It ignores static constructors, code in a lambda, because it often runs later, and projects that reference a test framework.

### GRD3001

The code uses a member that the project does not allow, for example because tests need to replace the clock. List the members with their full name in the `.editorconfig`, and allow them again where the replacement itself needs them:

```ini
[*.cs]
guardrails.restricted_members = System.DateTime.Now, System.DateTime.UtcNow, System.Threading.Thread.Sleep

[src/MyApp/SystemClock.cs]
guardrails.restricted_members =
```

A method includes all its overloads. Write a generic type without its type parameters: `System.Threading.Tasks.Task.ConfigureAwait` includes the method of `Task<TResult>`. The rule reports methods, properties, fields and events, but not constructors, and it does not report a `nameof`. It cannot tell you when a member does not exist, because the project may not reference its type.

### GRD4001

A warning is suppressed without an explanation. Write the reason of a `#pragma warning disable` as a comment behind it or directly above, and that of a `[SuppressMessage]` or `[UnconditionalSuppressMessage]` into its `Justification`.

```csharp
#pragma warning disable CA1031 // A faulty plugin must not stop the application

[SuppressMessage("Performance", "CA1822", Justification = "Called through reflection")]
```

The rule does not see warnings that are turned off in the `.editorconfig` or with `NoWarn`.

### GRD4002

A `catch` without any code hides the exception. Handle it, or explain in a comment why it can be ignored:

```csharp
catch (IOException)
{
    // The file is only a cache, so it is created again
}
```

The rule also applies to specific exceptions like the `IOException` above. [CA1031](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1031) reports code that catches general exceptions, whether or not it handles them.

### GRD4003

The argument of a call is `true`, `false` or `null`, so the reader cannot see what it stands for. Write the name of the parameter:

```csharp
Export(orders, true, null);
Export(orders, includeHeader: true, culture: null);
```

The rule does not report the only argument of a call, because the name of the method usually explains it. It also ignores arguments of a generic parameter, like in `dictionary.Add(key, true)`, and calls in an expression tree, which does not support named arguments in every version of C#.

### GRD4004

Other members separate an overload from the previous one with the same name, so it is easy to miss. The rule applies to methods and constructors within one part of a type. It only compares overloads with the same accessibility, and static ones only with static ones, because many layouts order the members like this.

The code fix is not available when the members before contain a directive like `#if` or `#region`.

### GRD4005

An XML comment marks a keyword only as code, so tools cannot highlight or link it as a keyword:

```csharp
/// <returns>The name, or <c>null</c>.</returns>
/// <returns>The name, or <see langword="null" />.</returns>
```

The rule applies to the reserved keywords of C#, `async` and `await`. It does not report other contextual keywords like `value`, because they are also common names, and neither a keyword in a list with other values like `<c>none</c>, <c>new</c> or <c>all</c>`. The compiler only reads XML comments when `GenerateDocumentationFile` is set, so without it the rule reports nothing in a build.

### GRD4006

A type is in a file with another name, either because the file has a different name or because it contains several types. Move the type into its own file, or nest it in the type it belongs to.

The name of the file only counts up to the first dot, so `Order.Validation.cs` can contain a part of `Order`, and `MainWindow.xaml.cs` the class `MainWindow`. Write a generic type as `Result.cs` or `Result{T}.cs`. The rule does not report nested types, delegates and types with the `file` modifier.

### GRD4007

A `foreach` loop declares its variable with an explicit type. The compiler then casts each element without a warning, also when this loses data or throws an exception:

```csharp
int[] values = [1000, 0];
foreach (byte value in values) // 232, 0
foreach (var value in values)  // 1000, 0
```

The rule does not report a loop over a collection without an element type, like `ArrayList`, because `var` would be an `object` there. It also ignores tuples that get other names for their elements. The code fix is not available when the loop really casts the elements, because `var` then changes the code: check whether the cast is intended, and write it into the collection, for example with `Cast<T>()`.

The rule is off by default. Turn it on in the `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.GRD4007.severity = warning
```

### GRD4008

A statement declares several variables, fields or events, like `int width = 800, height = 400;`. Write one declaration per statement. The rule does not report the variables at the start of a `for`, `fixed` or `using` block.

The code fix is not available when the declaration contains a comment or an attribute.

The rule is off by default. Turn it on in the `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.GRD4008.severity = warning
```

### GRD4009

A normal comment is directly above a type or a member. An XML comment is better there: editors show it where the member is used, and it moves together with the member.

```csharp
// The device needs this time to restart
private const int Delay = 500;

/// <remarks>
///     The device needs this time to restart
/// </remarks>
private const int Delay = 500;
```

The rule does not report a comment with an empty line below it, the reason for a `#pragma warning disable`, and comments for tools like `// ReSharper disable`. The code fix writes the text into `<remarks>`. It is not available when the member already has an XML comment. Check first that the comment is no code that was only turned off.

The rule is off by default. Turn it on in the `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.GRD4009.severity = warning
```

### GRD4010

The null-forgiving operator `!` turns off the warning of the compiler, so it needs a reason like any other suppression. Write it as a comment above the statement or behind it:

```csharp
// The window is always set after the start
Show(application.MainWindow!);
```

The rule only reports the first `!` of a statement. Often the code can do without it, for example with the `is { } window` pattern or a `required` property.

The rule is off by default. Turn it on in the `.editorconfig`, but not for tests, where a wrong `!` only lets the test fail:

```ini
[src/**.cs]
dotnet_diagnostic.GRD4010.severity = warning
```

### GRD4011

The name of a method that returns a `Task`, a `ValueTask` or an `IAsyncEnumerable<T>` does not end in `Async`. A part behind an underscore is allowed, like the unit in `GetDelayAsync_ms`, and so is a name that ends in `AsyncEnumerable`, like `ToAsyncEnumerable`.

The rule does not report overrides, interface implementations and `Main`, because their name is given. It also ignores local functions, and methods with an attribute, because they often belong to a framework: tests, commands or web endpoints for example.

The rule is off by default. Turn it on in the `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.GRD4011.severity = warning
```

### GRD4012

A line has too many characters. A tab counts as many as the `tab_width` in the `.editorconfig`, or 4 without it.

The rule does not report a line that cannot be wrapped: a directive like `#pragma`, a line in a string over several lines, or a word like a URL that is too long on its own.

```ini
[*.cs]
dotnet_diagnostic.GRD4012.max_line_length = 120
```

### GRD4013

The members of a type are not in the configured order, which is by default:

```ini
[*.cs]
dotnet_diagnostic.GRD4013.member_order = public_enum, constant, static_field, readonly_field, field, constructor, event, property, method, dispose, finalizer, type
```

- `readonly_field` and `field` are the ones that are not static.
- `event` includes delegates, `property` includes indexers and `method` includes operators.
- `dispose` stands for the methods `Dispose`, `DisposeAsync` and `DisposeAsyncCore`.
- `type` stands for nested types, and also for enums that are not public.

When you leave out a kind, its members stay behind the member above them. A field directly above the property that uses it belongs to the property. The rule reports a type only once, and ignores types with a `[StructLayout]`, because the order of their fields matters.

The code fix sorts the whole type and keeps the order within each kind. It is not available when the type contains a directive like `#if` or `#region`, or when a static field would move above the initializer of a static property.

### GRD4014

A comparison, a calculation or a `switch` uses a number or a string without a name. Write it into a constant:

```csharp
private const int MaxRetryCount = 3;

if (retryCount > MaxRetryCount)
```

The rule does not report:

- empty strings and the numbers in `allowed_numbers`
- a multiplication or division with a power of ten, because it converts a unit
- values in a static field or `GetHashCode`
- values outside of logic, like an argument or the value of a variable
- projects that reference a test framework

```ini
[*.cs]
dotnet_diagnostic.GRD4014.allowed_numbers = -1, 0, 1, 2
dotnet_diagnostic.GRD4014.report_strings = true
```

Set `report_strings` to `false` in a project that compares many names, like an analyzer or a source generator. The rule then only reports numbers.

### GRD5001

An interpolated string or a concatenation formats a number or a date with the current culture, so the same code creates different text on another machine.

```csharp
string text = $"{price} EUR"; // "1.5 EUR" or "1,5 EUR"
string text = string.Create(CultureInfo.InvariantCulture, $"{price} EUR"); // always "1.5 EUR"
```

Use `FormattableString.Invariant($"...")` before .NET 6, or `CultureInfo.CurrentCulture` for text that is meant for the user. Formats that are the same in every culture, like `{date:O}` or `{number:X}`, are not reported. Combine the rule with [CA1305](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1305), which reports method calls like `price.ToString()`.

The culture also decides about the sign of a negative integer, for example in Swedish. Most integers are an index or a count, so the rule only reports them with a format like `{number:N0}`, unless you turn it on. It then still ignores integers that cannot be negative, like `list.Count`.

```ini
[*.cs]
dotnet_diagnostic.GRD5001.report_integers = true
```

The code fix uses the invariant culture, so check whether the text is meant for the user before you apply it.

### GRD5002

The caller of an `async void` method can neither await it nor catch its exceptions, which end the process. Return a `Task` instead. A lambda is `async void` when it is passed as an `Action`, for example in `list.ForEach(async item => ...)`.

Event handlers, overrides and interface implementations are not reported, because their signature is given.

The code fix returns a `Task` from a method or local function. Check the callers afterwards, because they do not await it yet. It is not available for lambdas and partial methods.

### GRD5003

`Result`, `Wait()` or `GetAwaiter().GetResult()` blocks the thread until a task is completed, which can cause a deadlock. Use `await` instead.

The rule does not report a task when the same member checks before that it is completed, with `IsCompleted`, `IsCompletedSuccessfully` or `Status` and `TaskStatus.RanToCompletion`, or when it is the parameter of a `ContinueWith`. Turn on [CA1849](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1849) as well: it reports most blocking calls in methods that return a task, so this rule only reports there what CA1849 misses, for example a `ValueTask`.

The code fix is only available in a function that is already `async`, because another return type also changes the callers. An exception is then no longer wrapped in an `AggregateException`.

### GRD5004

A call leaves out the cancellation token, although the called method or one of its overloads takes one and the code has one available. The call then continues after a cancellation.

```csharp
public async Task Handle(RequestContext context)
{
    await repository.Load(1); // continues when the request is aborted
    await repository.Load(1, context.CancellationToken);
}
```

The rule suggests the first token it finds: a parameter or variable of the function, a member of a parameter, or a field or property of the type. It ignores:

- a variable that is declared without a token, for example with `CancellationToken.None`
- a field or property that can change, because it often has the token of another operation
- a token of a service from the primary constructor
- a call that already passes a `CancellationTokenSource`

Pass `CancellationToken.None` when the call must not be canceled. The rule also reports everything that [CA2016](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca2016) does, so turn that one off to avoid duplicates.

## Test conventions

The package [Testably.Guardrails.TestConventions](https://github.com/Testably/Guardrails/blob/main/Source/Testably.Guardrails.TestConventions/README.md) contains separate rules for test projects, like the names and the order of the tests.

## Attributes

The package adds an internal attribute in the namespace `Testably.Guardrails` to your project. The compiler does not write its usages into your assembly, so there is no reference at runtime.

- `[AllowComplexity(Max = ..., Reason = "...")]` allows a higher complexity for a member or a type.

When a project sees the attribute of another project through `InternalsVisibleTo`, the compiler reports the conflict as `CS0436`. Define the constant `GUARDRAILS_EXCLUDE_ATTRIBUTES` in the project that is named in `InternalsVisibleTo`, which then uses the attribute of the other project:

```xml
<PropertyGroup>
  <DefineConstants>$(DefineConstants);GUARDRAILS_EXCLUDE_ATTRIBUTES</DefineConstants>
</PropertyGroup>
```
