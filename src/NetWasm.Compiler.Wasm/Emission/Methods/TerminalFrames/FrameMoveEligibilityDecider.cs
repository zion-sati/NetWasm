// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;

internal sealed class FrameMoveEligibilityDecider(IArgumentSignatureTypeResolver argumentTypes) : IFrameMoveEligibilityDecider
{
    private readonly IArgumentSignatureTypeResolver _argumentTypes =
        argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public bool Decide(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots, bool copyTails)
    {
        // Without tail copies (Os, Oz) only a root frame moves: a value frame placed in an arm leaves the
        // roots it holds to the root frame, whose publication at every safepoint costs more code than
        // the move saves.
        if ((layout.Size == 0 && roots.SlotCount == 0) || (!copyTails && layout.Size != 0) ||
            !method.ExceptionGroups.IsEmpty ||
            // A value-type argument's parameter becomes its frame copy's address at frame entry.
            layout.ArgumentOffsets.Keys.Any(index =>
                _argumentTypes.Resolve(method.Header, index).StackKind == CliValueKind.ValueType) ||
            !layout.NativeArgumentOffsets.IsEmpty ||
            !layout.MemberScratchOffsets.IsEmpty || !layout.MemberResultOffsets.IsEmpty || !layout.CallReceiverOffsets.IsEmpty ||
            method.Body.Regions.Length < 2)
        {
            return false;
        }

        return layout.SpilledScalarLocals.All(index => layout.LocalOffsets.ContainsKey(index) &&
            method.Header.LocalSignatureTypes[index].StackKind is
                CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8 or CliValueKind.NativeInt &&
            !IsNarrowStorage(method.Header.LocalSignatureTypes[index]));
    }

    private static bool IsNarrowStorage(CliTypeIdentity type) =>
        // Match the narrow sign/zero-extending loads used by ManagedMemoryEmitter.
        // Wasm stack-slot size alone does not encode those storage semantics.
        (type.StackStorageType ?? type).CanonicalName is
            "primitive:i1" or "primitive:u1" or "primitive:i2" or "primitive:u2" or
            "primitive:bool" or "primitive:char";
}
