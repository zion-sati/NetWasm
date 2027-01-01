// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool Argument, int Index);

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

// Calls the copy, stores what it returns for each variable, and leaves the method's own result on the stack.
internal sealed class ReturnedArgumentCallWriter(IReturnedValueMembersResolver members) : IReturnedArgumentCallWriter
{
    private readonly IReturnedValueMembersResolver _members = members ?? throw new ArgumentNullException(nameof(members));

    public (ImmutableArray<(CilOperation Operation, CilOperand Operand)> Code, CliTypeIdentity? Local) Write(CilOperation operation, ReturnedArgumentCall call, int local)
    {
        ArgumentNullException.ThrowIfNull(call);
        var signature = call.Callee.Signature;
        var ownResults = signature.ReturnType == CliValueKind.Void ? 0 : 1;
        ImmutableArray<CliTypeIdentity> values =
            [.. ownResults == 0 ? ImmutableArray<CliTypeIdentity>.Empty : [signature.ReturnSignatureType], .. call.Lent.Select(static lent => lent.Type)];
        var several = values.Length == 1 ? null : _members.Resolve(values);
        var parameters = signature.ParameterSignatureTypes.ToBuilder();
        foreach (var lent in call.Lent) parameters[lent.Argument - call.Callee.FirstParameterArgument] = lent.Type;
        var copy = call.Callee with
        {
            Signature = new MethodSignatureModel(several?.Type ?? values[0], parameters.ToImmutable()),
            ReturnedArguments = new ReturnedArgumentSet([.. call.Lent.Select(static lent => lent.Argument)], values, signature),
        };
        (CilOperation, CilOperand) called = (operation, new CilOperand.MethodInstance(copy));
        if (several is null) return ([called, Store(call.Lent[0].Variable)], null);
        return (
        [
            called,
            (CilOperation.StoreLocal, new CilOperand.Index(local)),
            .. call.Lent.SelectMany((lent, index) => Read(index + ownResults).Add(Store(lent.Variable))),
            .. ownResults == 0 ? [] : Read(0),
        ], several.Type);

        ImmutableArray<(CilOperation, CilOperand)> Read(int value) =>
        [
            (CilOperation.LoadLocalAddress, new CilOperand.Index(local)),
            (CilOperation.LoadField, new CilOperand.FieldInstance(several.Items[value])),
        ];
    }

    private static (CilOperation, CilOperand) Store(Slot variable) =>
        (variable.Argument ? CilOperation.StoreArgument : CilOperation.StoreLocal, new CilOperand.Index(variable.Index));
}
