# Testably.Guardrails

[![Nuget](https://img.shields.io/nuget/v/Testably.Guardrails)](https://www.nuget.org/packages/Testably.Guardrails)
[![Build](https://github.com/Testably/Guardrails/actions/workflows/build.yml/badge.svg)](https://github.com/Testably/Guardrails/actions/workflows/build.yml)
[![Quality Gate Status](https://sonarcloud.io/api/project_badges/measure?project=Testably_Guardrails&metric=alert_status)](https://sonarcloud.io/summary/new_code?id=Testably_Guardrails)
[![Coverage](https://sonarcloud.io/api/project_badges/measure?project=Testably_Guardrails&metric=coverage)](https://sonarcloud.io/summary/overall?id=Testably_Guardrails)

Roslyn analyzers that enforce architecture and code-quality rules at compile time.

> This project is under construction and contains no rules yet.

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
