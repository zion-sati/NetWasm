// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Of a delegate made by `ldftn; newobj`, the object it is over, as a lambda's captured values are; else as for any object.
internal sealed class DelegateObjectFinder(IFilledObjectFinder objects) : IFilledObjectFinder
{
    private readonly IFilledObjectFinder _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public int Find(IReadOnlyList<CilInstruction> instructions, int last)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        var isDelegate = last >= 2 && instructions[last].Operation == CilOperation.NewObject &&
            instructions[last - 1].Operation == CilOperation.LoadFunction;
        return _objects.Find(instructions, isDelegate ? last - 2 : last);
    }
}
