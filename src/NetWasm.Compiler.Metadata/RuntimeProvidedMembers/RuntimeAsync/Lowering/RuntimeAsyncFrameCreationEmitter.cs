// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncFrameCreationEmitter : IRuntimeAsyncFrameCreationEmitter
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncFrameCreationEmitter(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    // Made at the activation's first suspension, with a delegate to what resuming calls, and reused at every later one, a
    // resumption included: it comes back as the frame this activation resumes from.
    public ImmutableArray<CilBodyElement> Emit(CilBodyLocal frame, RuntimeAsyncFrameSlots frames, MethodInstanceModel resumes)
    {
        var runtime = _members();
        var constructor = runtime.Resolve(new RuntimeAsyncMember.Constructor(frames.Type));
        var reuse = new CilBodyLabel();
        return
        [
            Load(frame),
            Branch(CilOperation.BranchIfTrue, reuse),
            .. Target(resumes),
            Op(CilOperation.LoadFunction, new CilOperand.MethodInstance(resumes)),
            Op(CilOperation.NewObject, new CilOperand.MethodInstance(
                runtime.Resolve(new RuntimeAsyncMember.Constructor(constructor.Signature.ParameterSignatureTypes[0])))),
            Op(CilOperation.NewObject, new CilOperand.MethodInstance(constructor)),
            Store(frame),
            Mark(reuse),
        ];
    }

    // The target of the delegate a frame resumes through: none for a static method, the instance for a class's, and for a
    // value type's a boxed copy of this. Roslyn copies a value type's this into a local first thing, which the frame keeps,
    // so the resumed call never reads the box.
    private static ImmutableArray<CilBodyElement> Target(MethodInstanceModel method) =>
        method.Definition.IsStatic ? [Op(CilOperation.LoadNull)]
        : method.DeclaringType.IsValueType
            ? [Argument(0), Op(CilOperation.LoadObject, new CilOperand.TypeIdentity(method.DeclaringType)),
                Op(CilOperation.Box, new CilOperand.TypeIdentity(method.DeclaringType))]
            : [Argument(0)];
}
