using Godot;
using System;
using System.IO;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ArTest;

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
	public const string AssertionsDef = "ASSERTIONS";
	public const string DebugPrintsDef = "DEBUG_PRINTS";

	public enum DebugLevel // Higher == more debug messages
	{
		None = 0, // No debug messages
		Error = 1, // Errors only
		Warning = 2, // Warnings and errors
		Info = 3, // Everything not verbose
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
	[Conditional(AssertionsDef), DebuggerHidden, StackTraceHidden]
	public static void Assert(
		[DoesNotReturnIf(false)] bool bMustBe,
		string? userMsg = null,
		[CallerArgumentExpression(nameof(bMustBe))] string expr = null!
	) => AssertAndVerifyImpl(bMustBe, userMsg, expr);

	[DebuggerStepThrough, StackTraceHidden]
	public static void Verify(
		[DoesNotReturnIf(false)] bool bMustBe,
		string? userMsg = null,
		[CallerArgumentExpression(nameof(bMustBe))] string expr = null!
	) => AssertAndVerifyImpl(bMustBe, userMsg, expr);

	[DebuggerHidden, StackTraceHidden]
	private static void AssertAndVerifyImpl(bool bMustBe, string? userMsg = null, string expr = null!)
	{
		if (bMustBe) { return; }

#if !TEST
		GD.PrintErr($"{AnsiColors.Red}ASSERTION FAILED: {expr}");
		if (!string.IsNullOrEmpty(userMsg))
		{
			GD.PrintErr($"Message: {userMsg}");
		}

		PrintStackTrace(nSkippedFrames: 0, bIncludeGodotShit: false);
		GD.PrintErr(AnsiColors.Reset);
		ms_TreePtr?.Quit();
#endif

		throw new InvalidOperationException($"Debug assertion failed: {expr}");
	}

	#endregion .Assertions
	#region .Other Assertions

	/// <summary>
	/// Crashes the program in debug if the value is null, does nothing in release.
	/// </summary>
	[StackTraceHidden]
	public static T AsNonNull<T>([NotNull] T? testValue)
	{
		Assert(testValue is not null);
		return testValue;
	}

	/// <summary>
	/// Crashes the program in debug if the cast fails, but returns null in release.
	/// </summary>
	[StackTraceHidden]
	public static T Cast<T>(object? testValue)
	{
		Assert(testValue is T);
		return (T)testValue;
	}

	#endregion .Other Assertions
	#region .Printing

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Error"/> or higher.<br/>
	/// Unlike the others, this calls <see cref="GD.PrintErr"/>.
	/// </summary>
	[Conditional("DEBUG_PRINTS"), DebugPrintDebuggerVisibilty]
	public static void PrintError(string what) => PrintImpl(what, DebugLevel.Error, AnsiColors.Red);

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Warning"/> or higher.
	/// </summary>
	[Conditional("DEBUG_PRINTS"), DebugPrintDebuggerVisibilty]
	public static void PrintWarning(string what) => PrintImpl(what, DebugLevel.Warning, AnsiColors.Yellow);

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Info"/> or higher.
	/// </summary>
	[Conditional("DEBUG_PRINTS"), DebugPrintDebuggerVisibilty]
	public static void PrintInfo(string what) => PrintImpl(what, DebugLevel.Info, AnsiColors.White);

	/// <summary>
	/// Prints only when the debug level is <see cref="DebugLevel.Verbose"/>.
	/// </summary>
	[Conditional("DEBUG_PRINTS"), DebugPrintDebuggerVisibilty]
	public static void PrintVerbose(string what) => PrintImpl(what, DebugLevel.Verbose, AnsiColors.Blue);

	[Conditional("DEBUG_PRINTS"), DebugPrintDebuggerVisibilty]
	private static void PrintImpl(string what, DebugLevel dbglv, string color)
	{
		if (Level >= dbglv)
		{
			GD.Print($"{color}[{dbglv}] {what}");
		}
	}

	#endregion .Printing
	#region .Other

	[StackTraceHidden]
	private static void PrintStackTrace(int nSkippedFrames = 0, bool bIncludeGodotShit = false)
	{
		GD.PrintErr("Stack:");
		var trace = new StackTrace(nSkippedFrames, fNeedFileInfo: true);
		for (int i = 0, shownIndex = 1; i < trace.FrameCount; ++i)
		{
			var frame = trace.GetFrame(i)!;
			if (frame.GetMethod()?.DeclaringType == typeof(Debug))
			{
				continue;
			}

			if (frame.GetFileName() is null)
			{
				// We only get here when we are testing so far...
				break;
			}

			// Stop as soon as we get to godot stuff.
			if (!bIncludeGodotShit && frame.GetFileName()!.Contains("root/godot/"))
			{
				break;
			}

			var clazz = Path.GetFileNameWithoutExtension(frame.GetFileName());
			var file = ProjectSettings.LocalizePath(frame.GetFileName()).Replace("res://", "./");
			var meth = frame.GetMethod();
			var line = frame.GetFileLineNumber();
			var col = frame.GetFileColumnNumber();

			GD.PrintErr($"{AnsiColors.Red}[{shownIndex}] (class {clazz}) {meth} ({file}:{line}:{col})");
			shownIndex += 1;
		}
	}

	#endregion .Other
}
