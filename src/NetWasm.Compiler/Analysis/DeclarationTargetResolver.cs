// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// A virtual call runs the receiver's override. Any other call runs the method it names (ECMA-335 III.3.19), and dispatches on its
/// receiver only for what that method does with it: a struct's base.Equals compares the fields of the struct.
/// </summary>
internal sealed class DeclarationTargetResolver(IDispatchTargetResolver overrides) : IDeclarationTargetResolver
{
    private readonly IDispatchTargetResolver _overrides = overrides ?? throw new ArgumentNullException(nameof(overrides));

    public DispatchTargetModel? Resolve(DispatchDeclaration declaration, CliTypeIdentity receiver)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(receiver);
        return declaration.Operation == CilOperation.Call ? new(receiver, declaration.Declaration) : _overrides.Resolve(declaration.Declaration, receiver);
    }
}
