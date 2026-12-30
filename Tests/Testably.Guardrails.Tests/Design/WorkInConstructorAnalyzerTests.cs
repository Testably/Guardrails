using Microsoft.CodeAnalysis.Testing;
using Testably.Guardrails.Design;
using Testably.Guardrails.Tests.Verifiers;

namespace Testably.Guardrails.Tests.Design;

public sealed class WorkInConstructorAnalyzerTests
{
	[Test]
	[Arguments("File.{|#0:WriteAllText|}(\"a\", \"b\");", "File.WriteAllText")]
	[Arguments("Directory.{|#0:CreateDirectory|}(\"a\");", "Directory.CreateDirectory")]
	[Arguments("new FileInfo(\"a\").{|#0:Delete|}();", "FileInfo.Delete")]
	[Arguments("_ = {|#0:new FileStream(\"a\", FileMode.Open)|};", "new FileStream")]
	[Arguments("_ = {|#0:new StreamReader(\"a\")|};", "new StreamReader")]
	[Arguments("_ = Task.{|#0:Run|}(() => File.Delete(\"a\"));", "Task.Run")]
	[Arguments("_ = Task.Factory.{|#0:StartNew|}(() => { });", "TaskFactory.StartNew")]
	[Arguments("_ = {|#0:LoadAsync|}();", "MyClass.LoadAsync")]
	[Arguments("new Thread(() => { }).{|#0:Start|}();", "Thread.Start")]
	[Arguments("_ = {|#0:new Timer(_ => { }, null, 0, 100)|};", "new Timer")]
	[Arguments("_ = TimeProvider.System.{|#0:CreateTimer|}(_ => { }, null, TimeSpan.Zero, TimeSpan.Zero);", "TimeProvider.CreateTimer")]
	[Arguments("connection.{|#0:Open|}();", "DbConnection.Open")]
	public async Task WhenConstructorDoesWork_ShouldBeReported(string statement, string work)
		=> await Verify($"public MyClass(DbConnection connection) {{ {statement} }}",
			new DiagnosticResult(DiagnosticDescriptors.WorkInConstructor)
				.WithLocation(0)
				.WithArguments(work));

	[Test]
	public async Task WhenArgumentOfBaseConstructorDoesWork_ShouldBeReported()
		=> await Verify("public MyClass() : base(File.{|#0:ReadAllText|}(\"a\")) { }",
			new DiagnosticResult(DiagnosticDescriptors.WorkInConstructor)
				.WithLocation(0)
				.WithArguments("File.ReadAllText"));

	[Test]
	[Arguments("public MyClass() { _ = File.Exists(\"a\"); _ = File.GetAttributes(\"a\"); }")]
	[Arguments("public MyClass() { _ = Directory.EnumerateFiles(\"a\"); }")]
	[Arguments("public MyClass() { _ = Task.FromResult(1); _ = new ValueTask<int>(1).AsTask(); }")]
	[Arguments("public MyClass() { Func<Task> load = () => LoadAsync(); Task Load() => LoadAsync(); }")]
	[Arguments("public MyClass() { _ = new Timer(_ => { }); _ = new Timer(_ => { }, null, Timeout.Infinite, 1); }")]
	[Arguments("public MyClass() { _ = new Timer(_ => { }, null, Timeout.InfiniteTimeSpan, TimeSpan.Zero); }")]
	[Arguments("public MyClass(Stream stream) { _ = new StreamReader(stream); }")]
	[Arguments("public MyClass(Door door) { door.Open(); }")]
	[Arguments("static MyClass() { File.Delete(\"a\"); }")]
	[Arguments("void Method() { File.Delete(\"a\"); }")]
	public async Task WhenConstructorOnlySetsUpTheObject_ShouldNotBeReported(string member)
		=> await Verify(member);

	private static async Task Verify(string member, params DiagnosticResult[] expected)
		=> await AnalyzerVerifier<WorkInConstructorAnalyzer>.VerifyAsync(
			$$"""
			  using System;
			  using System.Data.Common;
			  using System.IO;
			  using System.Threading;
			  using System.Threading.Tasks;

			  class MyClass : Base
			  {
			  	{{member}}
			  	static async Task LoadAsync() => await Task.Yield();
			  }
			  class Base { public Base(string text = "") { } }
			  class Door { public void Open() { } }
			  """, expected: expected);
}
