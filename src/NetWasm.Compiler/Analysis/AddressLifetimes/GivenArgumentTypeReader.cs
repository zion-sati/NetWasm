// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal sealed class GivenArgumentTypeReader(IArgumentTypeReader argumentTypes) : IGivenArgumentTypeReader
{
    private readonly IArgumentTypeReader _argumentTypes = argumentTypes ?? throw new ArgumentNullException(nameof(argumentTypes));

    public ImmutableArray<CliTypeIdentity> Read(AddressedCallee callee)
    {
        var (method, constructed) = callee;
        return
        [
            .. Enumerable.Range(0, method.FirstParameterArgument + method.Signature.ParameterSignatureTypes.Length)
                .Skip(constructed ? 1 : 0)
                .Select(argument => _argumentTypes.Read(method, argument)!.Unmodified()),
        ];
    }
}
