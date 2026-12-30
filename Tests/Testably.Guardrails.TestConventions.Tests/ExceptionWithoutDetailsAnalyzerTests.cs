using Testably.Guardrails.TestConventions.Tests.Verifiers;

namespace Testably.Guardrails.TestConventions.Tests;

public sealed class ExceptionWithoutDetailsAnalyzerTests
{
	[Test]
	[Arguments("await That(Act).[|Throws<Exception>|]();")]
	[Arguments("await That(Act).[|ThrowsExactly<Exception>|]();")]
	[Arguments("await That(Act).[|Throws|](typeof(Exception));")]
	[Arguments("await That(Act).[|Throws<Exception>|]().Because(\"it fails\");")]
	[Arguments("await That(Act).[|Throws<Exception>|]().Within(1);")]
	[Arguments("await That(Act).[|Throws<Exception>|]().WithoutInner();")]
	[Arguments("Func<Task> nested = async () => await That(Act).[|Throws<Exception>|]();")]
	public async Task WhenOnlyTheTypeIsChecked_ShouldBeReported(string statement)
		=> await Verify(statement);

	[Test]
	[Arguments("await That(Act).Throws<Exception>().WithMessage(\"foo\");")]
	[Arguments("await That(Act).Throws<Exception>().Because(\"it fails\").WithMessage(\"foo\");")]
	[Arguments("await That(Act).Throws<Exception>().Which.HasMessage(\"foo\");")]
	[Arguments("await That(Act).Throws<Exception>().Whose(\"foo\");")]
	[Arguments("Exception exception = await That(Act).Throws<Exception>();")]
	[Arguments("Expectation expectation = That(Act).Throws<Exception>();")]
	[Arguments("await That(Act).DoesNotThrow();")]
	[Arguments("await new Other.ThatDelegate().Throws<Exception>();")]
	public async Task WhenTheExceptionIsCheckedOrUsed_ShouldNotBeReported(string statement)
		=> await Verify(statement);

	private static async Task Verify(string statement)
		=> await AnalyzerVerifier<ExceptionWithoutDetailsAnalyzer>.VerifyAsync(
			$$"""
			  class MyTests
			  {
			  	[Test] public async Task MyTest() { {{statement}} }
			  	static void Act() { }
			  	static aweXpect.Delegates.ThatDelegate That(Action act) => null;
			  }
			  class Expectation
			  {
			  	public Expectation Which => this;
			  	public Expectation Because(string reason) => this;
			  	public Expectation HasMessage(string message) => this;
			  	public Expectation Whose(string message) => this;
			  	public Expectation Within(int time) => this;
			  	public Expectation WithMessage(string message) => this;
			  	public Expectation WithoutInner() => this;
			  	public System.Runtime.CompilerServices.TaskAwaiter<Exception> GetAwaiter() => default;
			  }
			  namespace aweXpect.Delegates
			  {
			  	class ThatDelegate
			  	{
			  		public Expectation DoesNotThrow() => null;
			  		public Expectation Throws(Type type) => null;
			  		public Expectation Throws<T>() => null;
			  		public Expectation ThrowsExactly<T>() => null;
			  	}
			  }
			  namespace Other
			  {
			  	class ThatDelegate { public Expectation Throws<T>() => null; }
			  }
			  """);
}
