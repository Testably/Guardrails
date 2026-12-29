# Testably.Guardrails.TestConventions

[![Nuget](https://img.shields.io/nuget/v/Testably.Guardrails.TestConventions)](https://www.nuget.org/packages/Testably.Guardrails.TestConventions)

Roslyn analyzers for the conventions of test projects. They are more opinionated than the rules of [Testably.Guardrails](https://github.com/Testably/Guardrails), so they have a package of their own.

> This project is a prototype. Rules and options can still change.

## Installation

```shell
dotnet add package Testably.Guardrails.TestConventions
```

Add `--prerelease` as long as there is no stable version. The package needs the .NET 8 SDK or Visual Studio 2022 17.8 or later.

## Rules

All rules are warnings by default. Change the severity and the options in the `.editorconfig`.

The rules apply to the tests of TUnit, xUnit, NUnit and MSTest, also when their attribute derives from the one of the framework. A test class is a class that contains at least one test itself.

| Rule | Reports | Option | Default | Code fix |
|------|---------|--------|---------|----------|
| [GRT1001](#grt1001) | Test classes with a name that does not end in `Tests` | | | |

### GRT1001

The name of a test class does not end in `Tests`. The suffix separates the test class from the type under test. This also matters for nested classes: a class named `Create` or `Setup` hides a type or namespace with the same name in its tests.
