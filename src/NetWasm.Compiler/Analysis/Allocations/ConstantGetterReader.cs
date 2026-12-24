// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations;

// A static method without parameters whose body is one constant and a return, as Environment.CurrentManagedThreadId's
// getter is in a single-threaded build. The body must be what the call runs (IRunningBodyClassifier), and the call must do
// nothing else: run a static constructor, or warn that a method needs a JavaScript host. A NoInlining method keeps its
// calls, and a static virtual one answers by the type its call is constrained to. The constant must be of the kind the
// method returns, since a return converts one that is not: a double returned as float loses precision.
internal sealed class ConstantGetterReader(
    ICalleeMethodBodyReader methodBodies,
    IRunningBodyClassifier runningBodies,
    IMethodInitializationTriggerClassifier initializationTriggers) : IConstantGetterReader
{
    private readonly ICalleeMethodBodyReader _methodBodies = methodBodies ?? throw new ArgumentNullException(nameof(methodBodies));
    private readonly IRunningBodyClassifier _runningBodies = runningBodies ?? throw new ArgumentNullException(nameof(runningBodies));
    private readonly IMethodInitializationTriggerClassifier _initializationTriggers = initializationTriggers ??
        throw new ArgumentNullException(nameof(initializationTriggers));

    public CilInstruction? Read(MethodInstanceModel getter)
    {
        ArgumentNullException.ThrowIfNull(getter);
        if (getter.Definition is not { IsStatic: true, IsVirtual: false, IsNoInlining: false, RequiresJavaScriptHost: false } method ||
            getter.ArgumentCount != 0 || !_runningBodies.Runs(method) || _initializationTriggers.Classify(method) ||
            !_methodBodies.TryReadMethodBody(getter, out var body))
        {
            return null;
        }
        var instructions = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).Take(3).ToArray();
        return instructions is [var constant, { Operation: CilOperation.Return }] && Kind(constant.Operation) == getter.Signature.ReturnType
            ? constant
            : null;
    }

    private static CliValueKind? Kind(CilOperation constant) => constant switch
    {
        CilOperation.LoadInt32 => CliValueKind.I4,
        CilOperation.LoadInt64 => CliValueKind.I8,
        CilOperation.LoadFloat32 => CliValueKind.F4,
        CilOperation.LoadFloat64 => CliValueKind.F8,
        CilOperation.LoadVector128 => CliValueKind.V128,
        CilOperation.LoadNull => CliValueKind.ManagedReference,
        _ => null,
    };
}
