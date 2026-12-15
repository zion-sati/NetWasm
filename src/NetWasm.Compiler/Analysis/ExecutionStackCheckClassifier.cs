// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// Which methods check the execution stack, so that emission counts them as they run (CilMethodBody.ChecksExecutionStack).
// In a JavaScript host RuntimeHelpers.TryEnsureSufficientExecutionStack asks EngineStack, which lets a check pass without
// asking the host while the count has risen no more than the host vouched for. A method checks when its final body calls
// a check: RuntimeHelpers' two, EngineStack.HasHeadroom, a method that only forwards one (Regex's StackHelper), or
// EngineStack.DepthRise, which has no body to inline, so a body that holds a check inlined still calls it. The checks
// themselves and their forwarders are not counted: their caller is the level that checks.
internal sealed class ExecutionStackCheckClassifier(
    ITypeRepository types,
    ICalledMethodResolver calledMethods,
    ICalleeMethodBodyReader methodBodies) : IExecutionStackCheckClassifier
{
    private const string CompilerServices = "System.Runtime.CompilerServices";

    // How many forwarders may stand between a caller and a check.
    private const int ForwardingDepth = 4;

    // What a forwarder's body may hold: its one call, the return, and a local a compiler may keep the result in on its
    // way there.
    private static readonly ImmutableHashSet<CilOperation> ForwarderOperations =
    [
        CilOperation.Nop, CilOperation.Call, CilOperation.Return, CilOperation.StoreLocal, CilOperation.LoadLocal,
        CilOperation.Branch,
    ];

    private readonly ITypeRepository _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ??
        throw new ArgumentNullException(nameof(methodBodies));
    private readonly ConcurrentDictionary<string, bool> _checks = new(StringComparer.Ordinal);

    public bool ChecksExecutionStack(MethodInstanceModel method, CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        // The calls first: a method that calls no check is never read as a forwarder.
        return body.Instructions.Any(instruction =>
                instruction.Operation == CilOperation.Call &&
                _calledMethods.Resolve(instruction) is { } target &&
                (IsEngineStack(target.Definition) || IsCheck(target, ForwardingDepth))) &&
            !IsEngineStack(method.Definition) &&
            !IsCheck(method, ForwardingDepth);
    }

    // Only an answer found with every forwarding level left is kept: one found deeper in a chain may only have run out.
    private bool IsCheck(MethodInstanceModel method, int depth)
    {
        if (_checks.TryGetValue(method.CanonicalName, out var known)) return known;
        var check = Classify(method, depth);
        if (depth == ForwardingDepth) _checks.TryAdd(method.CanonicalName, check);
        return check;
    }

    private bool Classify(MethodInstanceModel method, int depth)
    {
        var definition = method.Definition;
        var type = _types.GetTypeDefinition(definition.DeclaringType);
        if (type.Namespace == CompilerServices && type.Name == "RuntimeHelpers" &&
            definition.Name is "EnsureSufficientExecutionStack" or "TryEnsureSufficientExecutionStack")
        {
            return true;
        }
        // A forwarder: static, without parameters, calling nothing but a check, whose result it returns.
        if (depth == 0 || !definition.IsStatic || !method.Signature.ParameterSignatureTypes.IsEmpty ||
            !_methodBodies.TryReadMethodBody(method, out var body))
        {
            return false;
        }
        var calls = body.Instructions.Where(static instruction => instruction.Operation == CilOperation.Call).ToArray();
        return calls.Length == 1 &&
            body.Instructions.All(static instruction => ForwarderOperations.Contains(instruction.Operation)) &&
            _calledMethods.Resolve(calls[0]) is { } target &&
            !IsEngineStack(target.Definition) &&
            IsCheck(target, depth - 1);
    }

    private bool IsEngineStack(MethodDefinitionModel definition)
    {
        var type = _types.GetTypeDefinition(definition.DeclaringType);
        return type.Namespace == CompilerServices && type.Name == "EngineStack";
    }
}
