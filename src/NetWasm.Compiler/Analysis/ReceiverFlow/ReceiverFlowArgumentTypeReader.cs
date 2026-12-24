// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

internal interface IReceiverFlowArgumentTypeReader
{
    // The type an argument has for the receiver flow: the type it is declared with, except that a struct method's this
    // has none. It is the address of a value that holds no reference of its own the flow follows, and a method the
    // flow cannot see does not offset it as it may an address passed as a parameter.
    CliTypeIdentity? Read(MethodInstanceModel method, int argument);
}

internal sealed class ReceiverFlowArgumentTypeReader(IArgumentTypeReader arguments) : IReceiverFlowArgumentTypeReader
{
    private readonly IArgumentTypeReader _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));

    public CliTypeIdentity? Read(MethodInstanceModel method, int argument) =>
        _arguments.Read(method, argument) is var type && argument < method.FirstParameterArgument &&
        type is { Shape: CliTypeShape.ManagedByReference } ? null : type;
}
