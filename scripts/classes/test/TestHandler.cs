using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;

namespace ArTest;

using static AnsiColors;

public partial class TestHandler : Godot.Node
{
	private struct TestClassResult
	{
		public int TestCount;
		public int PassingTestCount;
		public int IgnoredTestCount;
	}

	private const string sc_IndentationStr = "    ";

	private static TestHandler? s_Instance;


	public bool IsShowPassingTests { get; set; } = false;
	public bool IsPrintOrphanNodes { get; set; } = false;
	public bool IsStopOnFirstFail { get; set; } = false;

#if TEST
	private Task? m_WholeProgramTask;
#endif
	private int m_OrphanCount = 0;


	public static TestHandler GetInstance() => s_Instance!;


	/// <summary>
	/// Must call <see cref="RunTests"/> on _Ready, and <see cref="OnProcess"/> in _Process!
	/// </summary>
	public TestHandler()
	{
		s_Instance = this;
	}

	public override void _Ready()
	{
#if TEST
		m_WholeProgramTask = RunTestsImpl();
#else
		throw new InvalidProgramException("Forgot to define the TEST macro");
#endif
	}

	public override void _Process(double dt)
	{
#if TEST
		if (m_WholeProgramTask!.IsCompleted)
		{
			GetTree().Quit();
		}
#endif
	}

	private async Task RunTestsImpl()
	{
		Asserts.TreePtr = GetTree();

		var totalTestCount = 0;
		var totalPassingTestCount = 0;
		var totalIgnoredTests = 0;

		var testClasses = Assembly.GetExecutingAssembly().GetTypes()
			.Where(c => c.IsSubclassOf(typeof(TestSuit)))
			.ToArray();
		
		var runFirstClasses = testClasses
			.Where(c => c.GetCustomAttribute<RunThisOnlyAttribute>() != null)
			.ToArray();
		if (runFirstClasses.Length > 0)
		{
			if (runFirstClasses.Length > 1)
			{
				GD.Print($"Found a {Pink}{nameof(RunThisOnlyAttribute)}{Reset} on more than 1 test suite:");
				for (var i = 0; i < runFirstClasses.Length; ++i)
				{
					var clazz = runFirstClasses[i];
					GD.Print($"[{i+1}] #{Pink}{clazz.Name}{Reset}");
				}

				return;
			}

			var onlyClass = runFirstClasses[0];
			testClasses = [onlyClass];
			GD.Print($"Only running test suite: {Pink}{onlyClass.Name}{Reset}.");
		}

		var runFirstMeths = testClasses
			.SelectMany(c => c.GetMethods().Where(m => m.GetCustomAttribute<RunThisOnlyAttribute>() != null))
			.ToArray();
		
		MethodInfo? onlyTest = null;
		if (runFirstMeths.Length > 0)
		{
			if (runFirstMeths.Length > 1)
			{
				GD.Print($"Found a {Yellow}{nameof(RunThisOnlyAttribute)}{Reset} on more than 1 test:");
				for (var i = 0; i < runFirstMeths.Length; ++i)
				{
					var meth = runFirstMeths[i];
					GD.Print($"[{i+1}] #{Cyan}{meth.Name}{Reset} from {Pink}{meth.DeclaringType!.Name}{Reset}");
				}

				return;
			}

			onlyTest = runFirstMeths[0];
			testClasses = [onlyTest.DeclaringType!];

			GD.Print($"Only running test: {FormatTestName(onlyTest)} from {Pink}{onlyTest.DeclaringType!.Name}{Reset}.");
		}

		foreach (var tclass in testClasses)
		{
			if (tclass.GetCustomAttribute<IgnoreAttribute>() != null)
			{
				totalIgnoredTests += tclass.GetMethods().Length;
				continue;
			}
			
			var tres = await HandleTestClass(tclass, onlyTest);
			totalTestCount += tres.TestCount;
			totalPassingTestCount += tres.PassingTestCount;
			totalIgnoredTests += tres.IgnoredTestCount;
		}

		var ignoredMsg = (totalIgnoredTests > 0) ? $" ({Yellow}{totalIgnoredTests}{Reset} ignored)" : "";

		if (totalTestCount == 0 && totalIgnoredTests == 0)
		{
			GD.Print($"{Yellow}Zero tests were ran...{Reset}");
		}
		else if (totalTestCount == totalIgnoredTests)
		{
			GD.Print($"{Yellow}All {totalIgnoredTests} tests were ignored...{Reset}");
		}
		else if (totalPassingTestCount + totalIgnoredTests == totalTestCount)
		{
			GD.Print($"{Green}ALL {totalTestCount} TESTS PASS! 🥳{Reset}{ignoredMsg}.");
		}
		else
		{
			GD.Print($"Overall {Green}{totalPassingTestCount}{Reset}/{totalTestCount} tests pass{ignoredMsg}.");
		}
	}

	private async Task<TestClassResult> HandleTestClass(Type tclass, MethodInfo? onlyRunThis = null)
	{
		var instance = tclass.GetConstructor([])!.Invoke([]);
		var res = new TestClassResult();
		
		Asserts.CurrTestClass = tclass.Name;
		var allMethods = tclass.GetMethods();
		var tMethods = (onlyRunThis != null) 
			? [onlyRunThis] 
			: allMethods.Where(m => m.GetCustomAttribute<TestAttribute>() != null);

		// Used to print the intro before the first failing test when passing tests are not shown.
		// We don't wanna print intros for classes with no failing tests in that case.
		bool bPrintClassIntro = true;

		if (IsShowPassingTests)
		{
			GD.Print("========================================================");
			GD.Print($"{Pink}{tclass.Name}:{Reset}");
			bPrintClassIntro = false;
		}

		try { tclass.GetMethod("BeforeAll")?.Invoke(instance, []); }
		catch (Exception ex) { PrintException(ex, "BeforeAll"); }

		bool bSkipFromNowOn = false;
		foreach (var tmeth in tMethods)
		{
			res.TestCount += 1;
			if (tmeth.GetCustomAttribute<IgnoreAttribute>() != null || bSkipFromNowOn)
			{
				res.IgnoredTestCount += 1;
				continue;
			}

			Asserts.CurrTestMethod = tmeth.Name;
			if (tmeth.GetParameters().Length > 0)
			{
				throw new InvalidProgramException($"Found a test ({Pink}{tmeth}{Reset}) that takes parameters, remove them.");
			}

			var bAsync = tmeth.GetCustomAttribute<AsyncStateMachineAttribute>() is not null;
			if (bAsync)
			{
				if (tmeth.ReturnType != typeof(Task))
				{
					throw new InvalidProgramException($"Async test {Pink}{tmeth}{Reset} must return Task");
				}
			}
			else 
			{
				if (tmeth.ReturnType != typeof(void))
				{
					throw new InvalidProgramException($"Sync test {Pink}{tmeth}{Reset} must return void");
				}
			}

			DoBeforeEachTest(tmeth);
			try { tclass.GetMethod("BeforeEach")?.Invoke(instance, []); }
			catch (Exception ex)
			{
				PrintException(ex, $"BeforeEach before {FormatTestName(tmeth)}");
				bSkipFromNowOn = IsStopOnFirstFail;
			}

			try
			{
				if (bAsync)
				{
					await (Task)tmeth.Invoke(instance, [])!;
				}
				else
				{
					tmeth.Invoke(instance, []);
				}
			}
			catch (Exception ex)
			{
				if (bPrintClassIntro)
				{
					GD.Print("========================================================");
					GD.Print($"{Pink}{tclass.Name}:{Reset}");
					bPrintClassIntro = false;
				}

				// The thrown exception is always TargetInvocationException when the test itself throws it, but 
				// sometimes the test awaits external stuff, that's where the exception is not that.
				if (ex.InnerException is TestAssertFailedException tex)
				{
					GD.Print(tex.Message.Indent(sc_IndentationStr));
				}
				else
				{
					PrintException(ex, $"{FormatTestName(tmeth)}"); 
				}

				bSkipFromNowOn = IsStopOnFirstFail;
			}

			// Then call the after test stuff.
			try { tclass.GetMethod("AfterEach")?.Invoke(instance, []); }
			catch (Exception ex) 
			{ 
				PrintException(ex, $"AfterEach after {FormatTestName(tmeth)}"); 
				bSkipFromNowOn = IsStopOnFirstFail;
			}

			// Wait for the frame to end first.
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			DoAfterEachTest(tmeth);

			res.PassingTestCount += 1;
			if (IsShowPassingTests)
			{
				GD.Print($"    {FormatTestName(tmeth)} {Green}passes!{Reset}");
			}
		}

		try { tclass.GetMethod("AfterAll")?.Invoke(instance, []); }
		catch (Exception ex) { PrintException(ex, "AfterAll"); }

		if (res.TestCount == 0 && res.IgnoredTestCount == 0)
		{
			GD.Print($"{Yellow}Zero tests were ran in of {Pink}{tclass.Name}{Yellow}...{Reset}");
			GD.Print("========================================================\n");
		}
		else if (res.TestCount == res.IgnoredTestCount)
		{
			GD.Print($"{Yellow}All {res.IgnoredTestCount} tests of {Pink}{tclass.Name}{Yellow} were ignored...{Reset}");
			GD.Print("========================================================\n");
		}
		else if (res.PassingTestCount + res.IgnoredTestCount == res.TestCount)
		{
			if (IsShowPassingTests)
			{
				GD.Print($"{Green}All tests of {Pink}{tclass.Name} {Green}pass!{Reset}");
				GD.Print("========================================================\n");
			}
		}
		else
		{
			GD.Print($"{Green}{res.PassingTestCount}{Reset}/{res.TestCount} tests of {Pink}{tclass.Name}{Reset} pass.");
			GD.Print("========================================================\n");
		}

		return res;
	}

	private static void PrintException(Exception ex, string messagePrefix)
	{
		var targetEx = ex is TargetInvocationException ? ex.InnerException : ex;
		var errMsg = $"{messagePrefix} {Red}failed{Reset}" +
			$" because of Unexpected {Red}'{targetEx!.GetType()}'{Reset}:\n" +
			$"{targetEx.Message}";
		GD.Print(errMsg.Indent(sc_IndentationStr));
		GD.Print(targetEx!.StackTrace);
	}


	private void DoBeforeEachTest(MethodInfo meth)
	{
	}

	private void DoAfterEachTest(MethodInfo meth)
	{
		var allOrphanBros = GetOrphanNodeIds();
		var nCurrTestOrphan = allOrphanBros.Count - m_OrphanCount;
		if (nCurrTestOrphan > 0)
		{
			GD.Print($"    {nCurrTestOrphan} {Red}orphan nodes detected{Reset}");
		}

		if (IsPrintOrphanNodes)
		{
			PrintOrphanNodes();
		}

		m_OrphanCount = allOrphanBros.Count;
	}

	private static string FormatTestName(MethodInfo tmeth)
	{
		var name = tmeth.Name;
		if (!name.StartsWith("Test"))
		{
			return $"{Cyan}{name}{Reset}"; // Skip formatting for ill-formed names or simple names.
		}

		if (!name.Contains('_'))
		{
			return $"{Cyan}test {name[4..]}{Reset}";
		}
		else if (name.StartsWith("Test_"))
		{
			return $"{Cyan}test {name[5..]}{Reset}";
		}

		var firstUnderscoreIndex = name.IndexOf('_');
		var mainPart = name[4..firstUnderscoreIndex]; // Exclude the Test- prefix
		var rest = name[(firstUnderscoreIndex + 1)..].Replace('_', ' ');
		return $"{Cyan}test {mainPart} ({rest}){Reset}";
	}
}