// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.LibraryExceptions;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

// An exception can replace another once the program has both a throw and a clean-up, in whatever methods they are.
public sealed class LibraryReplacedExceptionsTests
{
    private readonly ExpansionSession _closure = new();

    public LibraryReplacedExceptionsTests() =>
        _closure.World.Define(LibraryExceptionMethods.TypeName, 0, LibraryExceptionMethods.CountMethodName, LibraryExceptionMethods.ReleaseMethodName);

    [Theory]
    [InlineData(CilExceptionRegionKind.Finally, true)]
    [InlineData(CilExceptionRegionKind.Fault, true)]
    [InlineData(CilExceptionRegionKind.Catch, false)]
    public void AThrowAndACleanUpReachTheReleaseOnce(CilExceptionRegionKind kind, bool replaces)
    {
        var recorder = new LibraryReplacedExceptions(_closure.World, _closure.World);

        recorder.Record(_closure.Session, Analysis("Guards", CilOperation.Nop, new CilOperand.None(), kind));
        Assert.Empty(_closure.Ledger.Pending);
        recorder.Record(_closure.Session, Analysis("Throws", CilOperation.Throw, new CilOperand.None()));
        recorder.Record(_closure.Session, Analysis("Throws again", CilOperation.Throw, new CilOperand.None(), kind));

        Assert.Equal(replaces, _closure.Ledger.Exceptions.CanReplace);
        string[] reached = replaces ? [LibraryExceptionMethods.ReleaseMethodName] : [];
        Assert.Equal(reached,
            _closure.Ledger.Pending.Select(static method => method.Definition.Name));
    }

    // It marks code that nothing reaches.
    [Fact]
    public void AThrowThatNeverRunsIsNone()
    {
        new LibraryReplacedExceptions(_closure.World, _closure.World).Record(
            _closure.Session, Analysis("Stops", CilOperation.Throw, new CilOperand.NeverRuns(), CilExceptionRegionKind.Finally));

        Assert.False(_closure.Ledger.Exceptions.CanReplace);
        Assert.Empty(_closure.Ledger.Pending);
    }

    [Fact]
    public void ACollectedProgramNeedsNoRelease()
    {
        new CollectedReplacedExceptions().Record(
            _closure.Session, Analysis("Throws", CilOperation.Throw, new CilOperand.None(), CilExceptionRegionKind.Finally));

        Assert.Empty(_closure.Ledger.Pending);
    }

    [Fact]
    public void TheRewriteFindsTheLibrarysMethods()
    {
        var methods = new ThrownExceptionMethodFinder(_closure.World, _closure.World).Find();

        Assert.Equal((LibraryExceptionMethods.CountMethodName, LibraryExceptionMethods.ReleaseMethodName),
            (methods.Count.Definition.Name, methods.Release.Definition.Name));
        Assert.Equal(LibraryExceptionMethods.TypeName, methods.Release.DeclaringType.FullName);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var recorder = new LibraryReplacedExceptions(_closure.World, _closure.World);
        Assert.Throws<ArgumentNullException>(() => recorder.Record(null!, Analysis("Run", CilOperation.Nop, new CilOperand.None())));
        Assert.Throws<ArgumentNullException>(() => recorder.Record(_closure.Session, null!));
        Assert.Throws<ArgumentNullException>("types", () => new LibraryReplacedExceptions(null!, _closure.World));
        Assert.Throws<ArgumentNullException>("methods", () => new LibraryReplacedExceptions(_closure.World, null!));
        Assert.Throws<ArgumentNullException>("types", () => new ThrownExceptionMethodFinder(null!, _closure.World));
        Assert.Throws<ArgumentNullException>("methods", () => new ThrownExceptionMethodFinder(_closure.World, null!));
    }

    private static ReachableMethodAnalysis Analysis(string name, CilOperation operation, CilOperand operand, params CilExceptionRegionKind[] regions)
    {
        var method = Method("Fixture.Owner", name, 1);
        var analysis = MethodAnalysis(method);
        return analysis with
        {
            Body = Managed(method, new CilMethodBody(method.Definition, 1, [], [new CilInstruction(0, 1, operation, operand), new(1, 2, CilOperation.Return, new CilOperand.None())])),
            ReachableRegions = [.. regions.Select(static kind => new CilExceptionRegion(kind, 0, 1, 1, 1, null, null))],
        };
    }
}
