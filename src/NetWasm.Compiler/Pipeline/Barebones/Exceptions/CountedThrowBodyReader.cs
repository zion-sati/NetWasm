// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones.Exceptions;

// The bodies of a program whose exceptions its own library deletes.
internal sealed class CountedThrowBodyReader(IMethodBodyReader bodies, ICountedThrowInserter throws) : IMethodBodyReader
{
    private readonly IMethodBodyReader _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly ICountedThrowInserter _throws = throws ?? throw new ArgumentNullException(nameof(throws));

    public CilMethodBody ReadMethodBody(MethodDefinitionModel method) => _throws.Insert(_bodies.ReadMethodBody(method));

    public CilMethodBody ReadMethodBody(MethodInstanceModel method) => _throws.Insert(_bodies.ReadMethodBody(method));
}
