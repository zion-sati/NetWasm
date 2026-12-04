// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Runtime.CompilerServices;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class NwcDiagnosticLoggingTests
{
    [Fact]
    public void ADefectsCauseAndItsThrowSiteFollowItsError()
    {
        var console = new RecordingConsole();

        Report(console, Caught(() => ThrowDefect(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
            "lowering the method failed with System.InvalidOperationException: broken", "C.M"), Caught(ThrowCause))));

        Assert.Equal("error NW1011: C.M: lowering the method failed with System.InvalidOperationException: broken",
            console.Lines[0]);
        var stack = Assert.Single(console.Lines[1..]).Split(Environment.NewLine);
        Assert.Equal(" ---> System.InvalidOperationException: broken", stack[0]);
        Assert.Contains(stack, line => line.TrimStart().StartsWith("at ", StringComparison.Ordinal) &&
            line.Contains(nameof(ThrowCause), StringComparison.Ordinal));
        var end = Array.IndexOf(stack, "   --- End of inner exception stack trace ---");
        Assert.Contains(nameof(ThrowDefect), stack[end + 1], StringComparison.Ordinal);
        Assert.All(stack[1..], line => Assert.True(line.TrimStart().StartsWith("at ", StringComparison.Ordinal) ||
            line.TrimStart().StartsWith("--- End of ", StringComparison.Ordinal), line));
    }

    [Fact]
    public void ADefectWithoutACauseIsFollowedByItsThrowSite()
    {
        var console = new RecordingConsole();

        Report(console, Caught(() => ThrowDefect(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
            "a frame slot is unassigned"), null)));

        Assert.Equal("error NW1011: a frame slot is unassigned", console.Lines[0]);
        var stack = Assert.Single(console.Lines[1..]).Split(Environment.NewLine);
        Assert.All(stack, line => Assert.StartsWith("   at ", line, StringComparison.Ordinal));
        Assert.Contains(nameof(ThrowDefect), stack[0], StringComparison.Ordinal);
    }

    // A diagnostic about the program or the command line is the user's to act on, so it stands alone.
    [Fact]
    public void ADiagnosticThatIsNotADefectIsItsErrorAlone()
    {
        var console = new RecordingConsole();

        Report(console, Caught(() => ThrowDefect(new CompilerDiagnostic(DiagnosticCode.UnsupportedMetadata,
            "runtime type identity for 'T' is not supported"), Caught(ThrowCause))));

        Assert.Equal(["error NW1003: runtime type identity for 'T' is not supported"], console.Lines);
    }

    [Fact]
    public void ADefectNeverThrownHasNoStackToFollowIt()
    {
        var console = new RecordingConsole();

        Report(console, new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "unthrown")));

        Assert.Equal(["error NW1011: unthrown"], console.Lines);
    }

    private static void Report(RecordingConsole console, CompilerException exception)
    {
        using var provider = new NwcConsoleLoggerProvider(console);
        provider.CreateLogger("NetWasm.Compiler.Cli.CompilerCli").Report(exception);
    }

    private static TException Caught<TException>(Func<TException> thrower)
        where TException : Exception
    {
        try
        {
            throw thrower();
        }
        catch (TException exception)
        {
            return exception;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static InvalidOperationException ThrowCause() =>
        throw new InvalidOperationException("broken");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static CompilerException ThrowDefect(CompilerDiagnostic diagnostic, Exception? cause) =>
        throw new CompilerException(diagnostic, cause);
}
