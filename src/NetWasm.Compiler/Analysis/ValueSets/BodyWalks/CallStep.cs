// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A call of one method, or of the targets of a dispatched one. A delegate's Invoke calls none the analysis sees: what the
// delegate was made with can run from anywhere (FunctionAddressStep).
internal sealed class CallStep(
    ICalledMethodResolver calls,
    ICallArgumentPasser arguments,
    IDispatchSiteKeyBuilder siteKeys,
    IMembership<string> dispatchSites,
    IReceiverReadingCallClassifier readers,
    IDelegateInvokeClassifier invokes,
    ICallResultReader results) : IValueFlowStep
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ICallArgumentPasser _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IDispatchSiteKeyBuilder _siteKeys = siteKeys ?? throw new ArgumentNullException(nameof(siteKeys));
    private readonly IMembership<string> _dispatchSites = dispatchSites ?? throw new ArgumentNullException(nameof(dispatchSites));
    private readonly IReceiverReadingCallClassifier _readers = readers ?? throw new ArgumentNullException(nameof(readers));
    private readonly IDelegateInvokeClassifier _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ICallResultReader _results = results ?? throw new ArgumentNullException(nameof(results));

    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.Call, CilOperation.CallVirtual];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (_calls.Resolve(instruction) is not { } callee) return false;
        var site = _siteKeys.Build(walk.Method, instruction.Offset);
        var dispatched = _dispatchSites.Contains(site) ? site : null;
        _arguments.Pass(walk, callee, dispatched);
        if (!callee.Definition.IsStatic)
        {
            var receiver = walk.Pop();
            if (!_readers.Classify(callee)) walk.Escape(walk.Block, receiver);
        }
        if (dispatched is not null) walk.Parts.Calls.Add(new(ValueCallKind.Dispatch, site, callee));
        else if (!_invokes.Classify(callee)) walk.Parts.Calls.Add(new(ValueCallKind.Direct, site, callee));
        if (callee.Signature.ReturnType != CliValueKind.Void) walk.Push(_results.Read(callee, dispatched));
        return true;
    }
}
