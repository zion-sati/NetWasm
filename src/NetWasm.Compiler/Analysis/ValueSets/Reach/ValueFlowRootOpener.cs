// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal sealed class ValueFlowRootOpener(
    IReceiverFlowProgramView view,
    IEntryCalledMethodClassifier entryCalled,
    IEnumerable<CliTypeIdentity> madeWithoutIL,
    RunningCode code,
    IMadeTypeRecorder made,
    IBoundaryOpener boundaries) : IValueFlowRootOpener
{
    private readonly IReceiverFlowProgramView _view = view ?? throw new ArgumentNullException(nameof(view));
    private readonly IEntryCalledMethodClassifier _entryCalled = entryCalled ?? throw new ArgumentNullException(nameof(entryCalled));
    private readonly IEnumerable<CliTypeIdentity> _madeWithoutIL = madeWithoutIL ?? throw new ArgumentNullException(nameof(madeWithoutIL));
    private readonly RunningCode _code = code ?? throw new ArgumentNullException(nameof(code));
    private readonly IMadeTypeRecorder _made = made ?? throw new ArgumentNullException(nameof(made));
    private readonly IBoundaryOpener _boundaries = boundaries ?? throw new ArgumentNullException(nameof(boundaries));

    public void Open()
    {
        foreach (var type in _madeWithoutIL) _made.Record(type);
        // A class constructor waits for its type (IClassConstructorStarter).
        foreach (var method in _view.Entries.Where(static method => method.Definition.Name != ".cctor")) _code.Reach(method);
        foreach (var body in _view.Bodies.Where(body => _entryCalled.Classify(body.Method.Definition))) _code.Reach(body.Method);
        foreach (var method in _view.Boundaries) _boundaries.Open(method);
        // The override a virtual function's address names is not known where it is taken.
        foreach (var method in _view.Callables.Where(static method => method.Definition.IsVirtual)) _boundaries.Open(method);
    }
}
