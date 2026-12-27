# Testably.Guardrails

[![Nuget](https://img.shields.io/nuget/v/Testably.Guardrails)](https://www.nuget.org/packages/Testably.Guardrails)
[![Build](https://github.com/Testably/Guardrails/actions/workflows/build.yml/badge.svg)](https://github.com/Testably/Guardrails/actions/workflows/build.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=Testably_Guardrails&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=Testably_Guardrails)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Testably_Guardrails&metric=coverage)](https://sonarcloud.io/summary/overall?id=Testably_Guardrails)

Roslyn analyzers that enforce architecture and code-quality rules at compile time.

> This project is a prototype. Rules and options can still change.

## Rules

All rules are warnings by default. Change the severity and the limits in the `.editorconfig`.

| Rule | Reports | Option | Default |
|------|---------|--------|---------|
| [GRD1001](#grd1001) | Members with a high cognitive complexity | `max_cognitive_complexity` | 15 |
| [GRD1003](#grd1003) | Control flow that is nested too deeply | `max_nesting_depth` | 4 |
| [GRD2001](#grd2001) | Methods and constructors with too many parameters | `max_parameters` | 7 |
| [GRD3001](#grd3001) | Dependencies on a forbidden namespace | `guardrails.forbidden_namespaces` | |

### GRD1001

The cognitive complexity of a member is too high. Every branch, loop, `catch`, conditional expression, `switch`, recursion and sequence of the same logical operator adds one. Branches, loops, `catch`, conditional expressions and `switch` add one more for each level they are nested in, where lambdas and local functions count as a level.

```ini
[*.cs]
dotnet_diagnostic.GRD1001.severity = warning
dotnet_diagnostic.GRD1001.max_cognitive_complexity = 15
```

Use `[AllowComplexity]` for an exception. On a type it applies to each member, and the attribute on a member takes precedence.

### GRD1003

An `if`, `switch`, `try` or loop is nested too deeply. Return early with guard clauses or extract a method. An `else if` does not add a level.

```ini
[*.cs]
dotnet_diagnostic.GRD1003.max_nesting_depth = 4
```

### GRD2001

A method or constructor has too many parameters. Group related parameters into a type. Overrides, interface implementations and `extern` methods are not reported, because their signature is given.

```ini
[*.cs]
dotnet_diagnostic.GRD2001.max_parameters = 7
```

### GRD3001

The code uses a namespace that an architecture rule forbids. The rule reports `using` directives and every type that is named in the code. It does not report a type that is only inferred, like in `var order = repository.Load();`.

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

A namespace that ends with `.*` includes itself and all namespaces below it, any other matches exactly. Code inside a forbidden namespace can always use it.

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
