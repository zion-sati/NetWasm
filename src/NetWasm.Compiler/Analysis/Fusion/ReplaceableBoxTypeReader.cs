// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Fusion;

// The type of a box locals can replace; an object made by a constructor is not one.
internal sealed class ReplaceableBoxTypeReader(IBoxedStructReader boxes) : IReplaceableObjectTypeReader
{
    private readonly IBoxedStructReader _boxes = boxes ?? throw new ArgumentNullException(nameof(boxes));

    public CliTypeIdentity? Read(CilInstruction instruction) => _boxes.Read(instruction);
}
