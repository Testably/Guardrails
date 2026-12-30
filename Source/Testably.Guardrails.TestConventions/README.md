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

The rules are warnings by default, except for those that are marked as off. Change the severity and the options in the `.editorconfig`.

The rules apply to the tests of TUnit, xUnit, NUnit and MSTest, also when their attribute derives from the one of the framework. A test class is a class that contains at least one test itself.

| Rule | Reports | Option | Default | Code fix |
|------|---------|--------|---------|----------|
| [GRT0001](#grt0001) | Configuration without effect | | | |
| [GRT1001](#grt1001) | Test classes with a name that does not end in `Tests` | | | |
| [GRT1002](#grt1002) | Tests with a name that does not match the pattern | `guardrails.test_name_pattern` | `[<Context>_]*Should<Outcome>` | |
| [GRT1003](#grt1003) | Tests that are not in alphabetical order | | | ✔ |
| [GRT1004](#grt1004) | Test classes that could be sealed | | | ✔ |
| [GRT1005](#grt1005) | Other members between the tests | | | ✔ |
| [GRT1006](#grt1006) | Files with several test classes (off by default) | | | |
| [GRT2001](#grt2001) | Tests with a comment in their body | | | |
| [GRT2002](#grt2002) | Tests without an empty line before the first assertion | | | ✔ |
| [GRT2003](#grt2003) | Expected exceptions without a check of the message | | | |
| [GRT3001](#grt3001) | Tests that use `Task.Delay` or `Thread.Sleep` | | | |

### GRT0001

The pattern for [GRT1002](#grt1002) is invalid, so the rule reports nothing. The build reports it, but the editor does not while you type.

### GRT1001

The name of a test class does not end in `Tests`. The suffix separates the test class from the type under test. This also matters for nested classes: a class named `Create` or `Setup` hides a type or namespace with the same name in its tests.

### GRT1002

The name of a test does not match the pattern. By default, it only has to end in `Should<Outcome>`. Set your own pattern in the `.editorconfig`, also with different ones for different folders:

```ini
[*.cs]
guardrails.test_name_pattern = [<Member>_][With|Without<Arrangement>_][When<Condition>_]Should<Outcome>
```

| Syntax | Meaning |
|--------|---------|
| `Should`, `_` | exactly this text |
| `<Outcome>` | letters and digits that start with an uppercase letter or a digit, up to the next `_`; the name is only for the reader |
| `[...]` | optional |
| `[...]*` | any number of times |
| `With\|Without` | one of these words |

An override is not reported, because its name is given.

### GRT1003

The tests of a class are not in alphabetical order. The underscore separates words, so `WhenA_ShouldFail` is before `WhenAb_ShouldFail`, and the case does not matter. The rule only reports the first test of a class, because the code fix sorts all of them.

Other members keep their place. A directive like `#if` or `#region` starts a new group that is sorted on its own.

### GRT1004

No other class derives from the test class, so it can be sealed. This shows that its tests only run once, and not again in a derived class.

The rule does not report an abstract class, a class with virtual members and a class with a derived one in the same project.

### GRT1005

A helper method or another member is between two tests of a class. Write it before the first or behind the last test, so that the tests are next to each other.

The rule only reports the first member of a class, because the code fix moves all of them behind the last test. The code fix is not available when a member starts with a directive like `#if` or `#region`.

### GRT1006

A file contains more than one class with tests. This also applies to nested classes: write each one into a file like `OrderTests.CancelTests.cs`, where the outer class is `partial`. An outer class without own tests does not count.

The rule is off by default. Turn it on in the `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.GRT1006.severity = warning
```

### GRT2001

The body of a test contains a comment. Nobody sees it when the test fails, so write the reason into the assertion:

```csharp
// The cache still contains the old value
await That(result).IsEqualTo(1);

await That(result).IsEqualTo(1).Because("the cache still contains the old value");
```

Use empty lines instead of comments like `// Arrange`. The rule only reports the first comment of a test. It allows comments that explain a `#pragma warning disable` or an empty `catch`, and those for tools like `// ReSharper disable` or `// language=json`.

### GRT2002

The first assertion of a test directly follows other code. An empty line shows where the assertions start.

The rule knows the assertions of aweXpect (`Expect.That`), all classes with a name that ends in `Assert`, and the extension method `Should()`. An expectation that is only stored in a variable is no assertion yet. The rule does not report an assertion that is the first statement, is nested in another statement like `if`, or follows a directive.

### GRT2003

The test only expects the type of an exception. It also succeeds when the code fails for another reason, for example when a different argument is `null`:

```csharp
await That(Act).Throws<ArgumentException>();

await That(Act).Throws<ArgumentException>().WithMessage("The name must not be empty");
```

The rule knows `Throws` and `ThrowsExactly` of aweXpect. Another check of the exception is also enough, like `WithParamName`, `WithInner` or `Whose`. The rule does not report a call when the test uses the exception that it returns.

### GRT3001

A test waits with `Task.Delay` or `Thread.Sleep`. This makes it slow, and it still fails when the delay is too short on a busy build server. Wait for the event itself, or use a virtual clock like the `MockTimeSystem` of [Testably.Abstractions](https://github.com/Testably/Testably.Abstractions).

The rule does not report an infinite delay, which only ends with a cancellation, a delay that limits the time for another task in `Task.WhenAny`, a delay in a `while` or `do` loop that waits for a condition, and a call that passes a `TimeProvider`. It does not see delays in helper methods.
