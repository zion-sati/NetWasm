// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The static type of the value the receiver pushes: `this` in an instance method, an argument or a local.
internal sealed class ReceiverStaticTypeReader(IArgumentTypeReader arguments) : IReceiverStaticTypeReader
{
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public CliTypeIdentity? Read(MethodInstanceModel method, CilMethodBody body, CilInstruction receiver) => receiver switch
    {
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index { Value: var argument } } => _arguments.Read(method, argument),
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } }
            when (uint)local < (uint)body.LocalSignatureTypes.Length => body.LocalSignatureTypes[local],
        _ => null,
    };
}
