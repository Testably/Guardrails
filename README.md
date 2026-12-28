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

All rules are warnings by default. Change the severity and the limits in the `.editorconfig`.

| Rule | Reports | Option | Default |
|------|---------|--------|---------|
| [GRD0001](#grd0001) | Configuration without effect | | |
| [GRD1001](#grd1001) | Members with a high cognitive complexity | `max_cognitive_complexity` | 15 |
| [GRD1003](#grd1003) | Control flow that is nested too deeply | `max_nesting_depth` | 4 |
| [GRD2001](#grd2001) | Methods and constructors with too many parameters | `max_parameters` | 7 |
| [GRD3001](#grd3001) | Dependencies on a forbidden namespace | `guardrails.forbidden_namespaces` | |
| [GRD3002](#grd3002) | Members that must not be used | `guardrails.restricted_members` | |
| [GRD4001](#grd4001) | Suppressed warnings without a reason | | |
| [GRD4002](#grd4002) | Exceptions that are ignored without a comment | | |
| [GRD5001](#grd5001) | Text that depends on the current culture | | |
| [GRD5002](#grd5002) | Methods and lambdas that are `async void` | | |
| [GRD5003](#grd5003) | Code that blocks until a task is completed | | |

### GRD0001

A dependency rule for [GRD3001](#grd3001) can never report anything: `To` is missing, a namespace is written incorrectly, `From` has no value, or `To` includes all of `From`. The same applies to a member for [GRD3002](#grd3002) that is written incorrectly. The build reports it, but the editor does not while you type.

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

### GRD2001

A method or constructor has too many parameters. Group related parameters into a type. Positional records are not reported, because they are such a type. Overrides, interface implementations and `extern` or `[LibraryImport]` methods are not reported, because their signature is given.

```ini
[*.cs]
dotnet_diagnostic.GRD2001.max_parameters = 7
```

### GRD3001

The code uses a namespace that an architecture rule forbids. The rule reports `using` directives, every type that is named in the code, and extension methods and static members that are used without the name of their type. When a `using` directive in the same file is already reported, it does not repeat it for these members. It does not report a type that is only inferred, like in `var order = repository.Load();`.

Declare rules between namespaces with an attribute. Without `From`, the rule applies to the whole project:

```csharp
[assembly: ForbiddenDependency(From = "MyApp.Domain.*", To = "MyApp.Infrastructure.*", Reason = "The domain must not know the database")]
```

Or forbid namespaces for a folder in the `.editorconfig`:

```ini
[src/MyApp.Domain/**.cs]
dotnet_diagnostic.GRD3001.severity = error
guardrails.forbidden_namespaces = MyApp.Infrastructure.*, Microsoft.EntityFrameworkCore.*
```

A namespace that ends with `.*` includes itself and all namespaces below it, any other matches exactly. Code inside a forbidden namespace can always use it. [GRD0001](#grd0001) reports a rule that has no effect.

### GRD3002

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

### GRD5001

An interpolated string or a concatenation formats a number or a date with the current culture, so the same code creates different text on another machine. Integers are included, because the culture decides about the negative sign.

```csharp
string text = $"{price} EUR"; // "1.5 EUR" or "1,5 EUR"
string text = string.Create(CultureInfo.InvariantCulture, $"{price} EUR"); // always "1.5 EUR"
```

Use `FormattableString.Invariant($"...")` before .NET 6, or `CultureInfo.CurrentCulture` for text that is meant for the user. Formats that are the same in every culture, like `{date:O}` or `{number:X}`, are not reported, and neither are integers that cannot be negative, like `list.Count`. Combine the rule with [CA1305](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1305), which reports method calls like `price.ToString()`.

### GRD5002

The caller of an `async void` method can neither await it nor catch its exceptions, which end the process. Return a `Task` instead. A lambda is `async void` when it is passed as an `Action`, for example in `list.ForEach(async item => ...)`.

Event handlers, overrides and interface implementations are not reported, because their signature is given.

### GRD5003

`Result`, `Wait()` or `GetAwaiter().GetResult()` blocks the thread until a task is completed, which can cause a deadlock. Use `await` instead.

The rule does not report a task when the same member checks its `IsCompleted` or `IsCompletedSuccessfully` before, or when it is the parameter of a `ContinueWith`. Turn on [CA1849](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1849) as well: it reports most blocking calls in methods that return a task, so this rule only reports there what CA1849 misses, for example a `ValueTask`.

## Attributes

The package adds two internal attributes in the namespace `Testably.Guardrails` to your project. The compiler does not write their usages into your assembly, so there is no reference at runtime.

- `[assembly: ForbiddenDependency(From = "...", To = "...", Reason = "...")]` declares an architecture rule.
- `[AllowComplexity(Max = ..., Reason = "...")]` allows a higher complexity for a member or a type.

When a project sees the attributes of another project through `InternalsVisibleTo`, the compiler reports the conflict as `CS0436`. Define the constant `GUARDRAILS_EXCLUDE_ATTRIBUTES` in the project that is named in `InternalsVisibleTo`, which then uses the attributes of the other project:

```xml
<PropertyGroup>
  <DefineConstants>$(DefineConstants);GUARDRAILS_EXCLUDE_ATTRIBUTES</DefineConstants>
</PropertyGroup>
```
