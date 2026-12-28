// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal sealed class CleanedObjectReader(IUnsharedObjectVerifier unshared, IRegionLocalVerifier ends) : ICleanedObjectReader
{
    private readonly IUnsharedObjectVerifier _unshared = unshared ?? throw new ArgumentNullException(nameof(unshared));
    private readonly IRegionLocalVerifier _ends = ends ?? throw new ArgumentNullException(nameof(ends));

    public CliTypeIdentity? Read(CilMethodBody body, int local, CilExceptionRegion region)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(region);
        return Made(body, local, region) is { } type && _unshared.IsUnshared(body, local, type) && _ends.EndsWith(body, local, region) ? type : null;
    }

    // The one class of the objects the local is given, right where each is made.
    private static CliTypeIdentity? Made(CilMethodBody body, int local, CilExceptionRegion region)
    {
        var code = body.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        CliTypeIdentity? type = null;
        for (var index = 1; index < code.Length; index++)
        {
            if (code[index] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } || stored != local) continue;
            if (region.Protects(code[index].Offset) || region.Handles(code[index].Offset) ||
                code[index - 1] is not { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value.DeclaringType: var made } } ||
                type is not null && type != made)
            {
                return null;
            }
            type = made;
        }
        return type;
    }
}
