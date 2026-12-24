// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncLocalBuilder : IRuntimeAsyncLocalBuilder
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members;

    public RuntimeAsyncLocalBuilder(Func<IRuntimeAsyncMemberResolver> members)
    {
        _members = members ?? throw new ArgumentNullException(nameof(members));
    }

    public RuntimeAsyncLocals Build(RuntimeAsyncMethod method)
    {
        var runtime = _members();
        var integer = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var mode = new CilBodyLocal(runtime.Resolve(RuntimeAsyncMember.Helper("TakeCallMode")).Signature.ReturnSignatureType);
        var contextsChanged = new CilOperand.FieldInstance(runtime.ContextsChanged);
        // The contexts the exits restore, in three locals (RuntimeAsync.CaptureExecution): the method enters no value
        // frame for them.
        var execution = new CilBodyLocal(
            runtime.Resolve(RuntimeAsyncMember.Helper("CaptureExecution")).Signature.ReturnSignatureType);
        var synchronization = new CilBodyLocal(
            runtime.Resolve(RuntimeAsyncMember.Helper("CaptureSynchronization")).Signature.ReturnSignatureType);
        return new(
            mode,
            new CilBodyLocal(integer),
            contextsChanged,
            execution,
            new CilBodyLocal(integer),
            synchronization,
            new CilBodyLocal(method.ReturnType),
            new CilBodyLocal(integer),
            new CilBodyLocal(integer),
            new CilBodyLocal(CliTypeIdentity.FromDefinition(runtime.Exception)),
            new CilBodyLocal(method.ReturnType),
            method.Result is null ? null : new CilBodyLocal(method.Result));
    }
}
