// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class LazyPieceStopRecorderTests
{
    private const string Host = CodeSplittingLibrary.Namespace + "." + CodeSplittingLibrary.LazyModuleHost;

    private readonly ExpansionSession _closure = new();

    [Fact]
    public void LoadingAPieceFromTheHostRootsTheStop()
    {
        _closure.World.Define(Host, 0, CodeSplittingLibrary.LoadFromHost, CodeSplittingLibrary.NotLoaded);
        var recorder = Recorder();

        recorder.Record(_closure.Session, Method(Host, 0));
        recorder.Record(_closure.Session, Method(Host, 0));

        Assert.Equal([Method(Host, 1).CanonicalName], _closure.Ledger.GeneratedCallees);
    }

    [Theory]
    [InlineData(Host, CodeSplittingLibrary.LoadAsync)]
    [InlineData(CodeSplittingLibrary.Namespace + ".Other", CodeSplittingLibrary.LoadFromHost)]
    [InlineData("Other." + CodeSplittingLibrary.LazyModuleHost, CodeSplittingLibrary.LoadFromHost)]
    public void AnotherMethodRootsNothing(string type, string name)
    {
        _closure.World.Define(type, 0, name, CodeSplittingLibrary.NotLoaded);

        Recorder().Record(_closure.Session, Method(type, 0));

        Assert.Empty(_closure.Ledger.GeneratedCallees);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        _closure.World.Define(Host, 0, CodeSplittingLibrary.LoadFromHost);
        Assert.Throws<ArgumentNullException>(() => Recorder().Record(null!, Method(Host, 0)));
        Assert.Throws<ArgumentNullException>(() => Recorder().Record(_closure.Session, null!));
    }

    private LazyPieceStopRecorder Recorder() => new(_closure.World, _closure.World, _closure.World, _closure.World);

    private MethodInstanceModel Method(string type, int index)
    {
        var key = _closure.World.FindType(type, "a test").Methods[index];
        return _closure.World.ResolveMethodInstance(key.Assembly, key.MetadataToken, "", 0);
    }
}
