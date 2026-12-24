// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

internal sealed class CompositeFormatCallResolver(
    ICalledMethodResolver calledMethods,
    ICalleeMethodBodyReader calleeBodies,
    ISwitchDecidedBranchPruner switchDecided,
    IFormatShapeReader shapes,
    IKeyJoinRecognizer keyJoins,
    IFormatForwardReader forwards) : ICompositeFormatCallResolver
{
    // How many forwarders a call may pass through to reach string.Format, as a namespace's SR.Format forwards to
    // CoreLib's, which forwards to it.
    private const int MaximumForwarders = 4;

    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeMethodBodyReader _calleeBodies = calleeBodies ??
        throw new ArgumentNullException(nameof(calleeBodies));
    private readonly ISwitchDecidedBranchPruner _switchDecided = switchDecided ??
        throw new ArgumentNullException(nameof(switchDecided));
    private readonly IFormatShapeReader _shapes = shapes ??
        throw new ArgumentNullException(nameof(shapes));
    private readonly IKeyJoinRecognizer _keyJoins = keyJoins ??
        throw new ArgumentNullException(nameof(keyJoins));
    private readonly IFormatForwardReader _forwards = forwards ??
        throw new ArgumentNullException(nameof(forwards));

    // By method: the call it makes, or none for a method that neither is string.Format nor passes its parameters on.
    private readonly ConcurrentDictionary<EntityKey, CompositeFormatCall?> _methods = new();

    public CompositeFormatCall? Resolve(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.Operation is not (CilOperation.Call or CilOperation.CallVirtual) ||
            _calledMethods.Resolve(instruction) is not { } method)
        {
            return null;
        }
        return _methods.GetOrAdd(method.Definition.Key, _ => Call(method, 0));
    }

    // The call a method makes when it is string.Format or StringBuilder.AppendFormat or forwards to string.Format,
    // through at most MaximumForwarders others.
    private CompositeFormatCall? Call(MethodInstanceModel method, int forwarders) =>
        _shapes.Read(method) is not { } shape ? null
        : shape.Builder || IsFormat(method) ? shape
        : forwarders < MaximumForwarders ? Forwards(method, shape, forwarders)
        : null;

    private static bool IsFormat(MethodInstanceModel method) =>
        method.Definition.Name == "Format" && method.DeclaringType.CanonicalName == "primitive:string";

    // Its body joins the key and its objects, a call of keys, or passes its parameters on to string.Format or a forwarder
    // to it, whose call it then makes.
    private CompositeFormatCall? Forwards(MethodInstanceModel method, CompositeFormatCall shape, int forwarders)
    {
        if (!_calleeBodies.TryReadMethodBody(method, out var read) || !read.ExceptionRegions.IsEmpty)
        {
            return null;
        }
        var body = _switchDecided.Prune(read);
        if (_keyJoins.Recognizes(body, shape))
        {
            return shape with { Keys = true };
        }
        // A Format overload of no supported shape (a span's or a CompositeFormat's, whose parameters a forwarder's
        // in-order loads cannot fill in valid IL) has no call, so no forwarder reaches it.
        return _forwards.Read(body, shape) is { } target &&
            Call(target, forwarders + 1) is { } reached && reached with { Keys = false } == shape
                ? reached
                : null;
    }
}
