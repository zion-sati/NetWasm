// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Cli.Tests;

// A failure no compiler stage reported: I/O and access errors are the host's (NW1014); anything else is a compiler
// defect (NW1011), not a missing input or an unwritable output (issue #259 read as a host failure).
public sealed class UnhandledFailureDiagnosticFactoryTests
{
    [Theory]
    [MemberData(nameof(HostFailures))]
    public void InputAndOutputFailuresAreTheHosts(Exception failure)
    {
        var diagnostic = Assert.IsAssignableFrom<IUnhandledFailureDiagnosticFactory>(
            new UnhandledFailureDiagnosticFactory(new StackTraceNativeFrameReader())).Create(failure);

        Assert.Equal(DiagnosticCode.HostFailure, diagnostic.Code);
        Assert.Equal(failure.Message, diagnostic.Message);
    }

    [Fact]
    public void AnyOtherFailureIsACompilerDefectThatKeepsItsType()
    {
        var diagnostic = new UnhandledFailureDiagnosticFactory(new StackTraceNativeFrameReader()).Create(
            new InvalidOperationException("Sequence contains more than one element"));

        Assert.Equal(DiagnosticCode.CompilerInvariant, diagnostic.Code);
        Assert.Equal(
            "NW1011: the compiler failed with System.InvalidOperationException: Sequence contains more than one element",
            diagnostic.ToString());
    }

    // A thrown defect carries where it was thrown and what it wraps, so a failure while loading metadata, which names
    // no method, can be located from the build log.
    [Fact]
    public void AThrownDefectCarriesItsStackTraceAndInnerException()
    {
        Exception thrown;
        try
        {
            ThrowWrapped();
            throw new InvalidOperationException("unreached");
        }
        catch (InvalidOperationException exception)
        {
            thrown = exception;
        }

        var message = new UnhandledFailureDiagnosticFactory(new StackTraceNativeFrameReader()).Create(thrown).Message;

        Assert.StartsWith("the compiler failed with System.InvalidOperationException: loading failed", message,
            StringComparison.Ordinal);
        Assert.Contains("System.FormatException: bad metadata", message, StringComparison.Ordinal);
        Assert.Contains(nameof(ThrowWrapped), message, StringComparison.Ordinal);
    }

    [Fact]
    public void ADefectsNativeFramesFollowItsStack()
    {
        var failure = new InvalidOperationException("loading failed");
        var reader = new FakeNativeFrameReader(new() { [failure] = [new(0x5010, 0x5000)] });

        var message = new UnhandledFailureDiagnosticFactory(reader).Create(failure).Message;

        Assert.Equal(
            "the compiler failed with System.InvalidOperationException: loading failed" + Environment.NewLine +
            "   native frames of System.InvalidOperationException: image 0x5000 +0x10",
            message);
    }

    // An input or output failure is the host's: its message is the whole diagnostic.
    [Fact]
    public void AHostFailureHasNoNativeFrames()
    {
        var failure = new FileNotFoundException("Could not find file 'App.dll'.");
        var reader = new FakeNativeFrameReader(new() { [failure] = [new(0x5010, 0x5000)] });

        Assert.Equal(failure.Message, new UnhandledFailureDiagnosticFactory(reader).Create(failure).Message);
    }

    private static void ThrowWrapped()
    {
        try
        {
            throw new FormatException("bad metadata");
        }
        catch (FormatException inner)
        {
            throw new InvalidOperationException("loading failed", inner);
        }
    }

    [Fact]
    public void CreateRejectsAMissingFailure()
    {
        Assert.Throws<ArgumentNullException>(() => new UnhandledFailureDiagnosticFactory(new StackTraceNativeFrameReader()).Create(null!));
    }

    public static TheoryData<Exception> HostFailures() => new()
    {
        new FileNotFoundException("Could not find file 'App.dll'."),
        new DirectoryNotFoundException("Could not find a part of the path 'out/'."),
        new UnauthorizedAccessException("Access to the path 'app.wasm' is denied."),
    };
}
