// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// Delegate.DynamicInvoke and the copying of a delegate have a case for each type of delegate.
internal sealed class DelegateTypeRule : IListedTypeRule
{
    public UnitTypeCaseReason Reason => UnitTypeCaseReason.DelegateTypes;

    public bool Lists(ListedType type, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Definition is { IsDelegate: true };
    }
}
