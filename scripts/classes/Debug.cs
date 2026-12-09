using Godot;
using System;
using System.IO;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;

namespace ArFactory;

// When Assertions are enabled, the debugger will allow you to step over them.
// When disabled, the debugger will completely ignore them as it should.
#if ASSERTIONS
using DebugAssertionDebuggerVisibiltyAttribute = DebuggerStepThroughAttribute;
#else
using DebugAssertionDebuggerVisibiltyAttribute = DebuggerHiddenAttribute;
#endif

#if DEBUG_PRINTS
using DebugPrintDebuggerVisibiltyAttribute = DebuggerStepThroughAttribute;
#else
using DebugPrintDebuggerVisibiltyAttribute = DebuggerHiddenAttribute;
#endif

internal static class Debug
{
	public enum DebugLevel // Higher == more debug messages
	{
		None    = 0, // No debug messages
		Error   = 1, // Errors only
		Warning = 2, // Warnings and errors
		Info    = 3, // Everything not verbose
		Verbose = 4, // EVERYTHING
	}

	private static SceneTree? ms_TreePtr;

	/// <summary>
	/// Defaults to <see cref="DebugLevel.Info"/>, which prints everything except verbose messages.
	/// </summary>
	public static DebugLevel Level 
	{
		get => ms_Level;
		set
		{
			Assert(Enum.IsDefined(value));
			ms_Level = value;
		}
	}

	private static DebugLevel ms_Level = DebugLevel.Info;


	public static void Init(SceneTree tree)
	{
		if (ms_TreePtr is not null)
		{
			// Can't assert, have to manually throw.
			throw new InvalidProgramException("`Init` called multiple times!");
		}
		ms_TreePtr = tree;
	}

	public static bool IsInitialized() => ms_TreePtr is not null;

	#region .Assertions
	
	[Conditional("ASSERTIONS")]
	[DebugAssertionDebuggerVisibilty]
	[StackTraceHidden] 
	public static void Assert([DoesNotReturnIf(false)] bool cond, string? msg = null)
	{
		AssertImpl(cond, $"Assertion Failed!", msg);
	}

	/// <summary>
	/// Asserts: <paramref name="subject"/> is an instance of <paramref name="expectedType"/>.
	/// </summary>
	[Conditional("ASSERTIONS")]
	[DebugAssertionDebuggerVisibilty] 
	[StackTraceHidden] 
	public static void AssertIs(object? subject, Type expectedType, string? msg = null)
	{
		AssertImpl(expectedType.IsInstanceOfType(subject), 
			$"AssertIs: expected '{subject.GetType()}' but got '{expectedType}'.", 
			msg);
	}

	/// <summary>
	/// Asserts the <paramref name="testValue"/> is equal to <paramref name="target"/> using the
	/// equality operator. Use <seealso cref="AssertRefEq"/> for reference comparison.
	/// </summary>
	[Conditional("ASSERTIONS")]
	[DebugAssertionDebuggerVisibilty] 
	[StackTraceHidden] 
	public static void AssertEq<T>(T? testValue, T? target, string? msg = null)
	{
		AssertImpl(EqualityComparer<T>.Default.Equals(testValue, target),
			$"AssertEq: expected '{target}' but got '{testValue}'.", 
			msg);
	}

	[Conditional("ASSERTIONS")]
	[DebugAssertionDebuggerVisibilty] 
	[StackTraceHidden] 
	public static void AssertRefEq<T>(T? testValue, T? target, string? msg = null)
	{
		AssertImpl(object.ReferenceEquals(testValue, target),
			$"AssertEq: expected '{target}' but got '{testValue}'.", 
			msg);
	}

	[Conditional("ASSERTIONS")]
	[DebugAssertionDebuggerVisibilty]
	[StackTraceHidden] 
	public static void AssertNotNull(object? testValue, string? msg = null)
	{
		AssertImpl(testValue is not null, "AssertNotNull: Expected non-null.", msg);
	}

	[Conditional("ASSERTIONS")]
	[DebuggerHidden]
	[StackTraceHidden] 
	private static void AssertImpl([DoesNotReturnIf(false)] bool bMustBe, string specialMsg, string? userMsg)
	{
		if (!bMustBe)
		{
#if TEST
			throw new InvalidOperationException($"Debug assertion failed: {specialMsg}");
#else
			GD.PrintErr($"\n{specialMsg}");
			if (!string.IsNullOrEmpty(userMsg))
			{
				GD.PrintErr($"Message: {userMsg}");
			}


			PrintStackTrace(3);
			// GD.PushError($"Assertion Failed! {msg}");
			ms_TreePtr?.Quit();
#endif
		}
	}

	#endregion .Assertions
	#region .Printing

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Error"/> or higher.<br/>
	/// Unlike the others, this calls <see cref="GD.PrintErr"/>.
	/// </summary>
	[Conditional("ASSERTIONS")]
	[DebugPrintDebuggerVisibilty]
	public static void PrintError(string what)
	{
		if (Level >= DebugLevel.Error) { GD.PrintErr($"Error: {what}"); }
	}

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Warning"/> or higher.
	/// </summary>
	[Conditional("ASSERTIONS")]
	[DebugPrintDebuggerVisibilty]
	public static void PrintWarning(string what)
	{
		if (Level >= DebugLevel.Warning) { GD.Print($"Warning: {what}"); }
	}
	
	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Info"/> or higher.
	/// </summary>
	[Conditional("ASSERTIONS")]
	[DebugPrintDebuggerVisibilty]
	public static void PrintInfo(string what)
	{
		if (Level >= DebugLevel.Info) { GD.Print($"Info: {what}"); }
	}

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Verbose"/>.
	/// </summary>
	[Conditional("ASSERTIONS")]
	[DebugPrintDebuggerVisibilty]
	public static void PrintVerbose(string what)
	{
		if (Level >= DebugLevel.Verbose) { GD.Print($"Verbose: {what}"); }
	}

	#endregion .Printing
	#region .Other

	[Conditional("ASSERTIONS")]
	[StackTraceHidden]
	private static void PrintStackTrace(int nSkippedFrames = 1, bool includeGodotShit = false)
	{
		GD.PrintErr("Stack:");
		var trace = new StackTrace(nSkippedFrames, fNeedFileInfo: true);
		for (var i = 0; i < trace.FrameCount; ++i)
		{
			var frame = trace.GetFrame(i)!;
			if (frame.GetFileName() is null)
			{
				// We only get here when we are testing so far...
				break;
			}
			
			// Stop as soon as we get to godot stuff.
			if (!includeGodotShit && frame.GetFileName()!.Contains("root/godot/"))
			{
				break;
			}

			var clazz = Path.GetFileNameWithoutExtension(frame.GetFileName());
			var file = frame.GetFileName();
			var meth = frame.GetMethod();
			var line = frame.GetFileLineNumber();
			var col = frame.GetFileColumnNumber();

			GD.PrintErr($"[{i + 1}] (class {clazz}) {meth} ({file}:{line}:{col})");
		}
	}
	
	#endregion .Other
}
