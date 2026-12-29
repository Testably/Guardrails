using Testably.Guardrails.CodeFixers;
using Testably.Guardrails.Reliability;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Reliability;

public sealed class AsyncVoidCodeFixProviderTests
{
	[Test]
	public async Task WhenLambda_ShouldNotBeFixed()
		=> await CodeFixVerifier<AsyncVoidAnalyzer, AsyncVoidCodeFixProvider>.VerifyNoFixAsync(
			"""
			class MyClass
			{
				System.Action _action = [|async|] () => await System.Threading.Tasks.Task.Yield();
			}
			""");

	[Test]
	public async Task WhenMethodOrLocalFunction_ShouldReturnTask()
		=> await CodeFixVerifier<AsyncVoidAnalyzer, AsyncVoidCodeFixProvider>.VerifyAsync(
			"""
			using System;

			class MyClass
			{
				static dynamic Delay() => null;

				/// <summary>First</summary>
				public async void [|First|]()
				{
					async void [|Local|]() => await Delay();
					Local();
					await Delay();
				}

				async /* why */ void [|Second|]() => await Delay();
			}
			""",
			"""
			using System;
			using System.Threading.Tasks;

			class MyClass
			{
				static dynamic Delay() => null;

				/// <summary>First</summary>
				public async Task First()
				{
					async Task Local() => await Delay();
					Local();
					await Delay();
				}

				async /* why */ Task Second() => await Delay();
			}
			""");

	[Test]
	public async Task WhenPartial_ShouldNotBeFixed()
		=> await CodeFixVerifier<AsyncVoidAnalyzer, AsyncVoidCodeFixProvider>.VerifyNoFixAsync(
			"""
			partial class MyClass
			{
				partial void MyMethod();
				async partial void [|MyMethod|]() => await System.Threading.Tasks.Task.Yield();
			}
			""");
}
