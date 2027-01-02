// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Every struct but the numbers, enums, decimal and DateTime, which have a TypeCode of their own. It must hold for each type
// RuntimeMemberExecution.IsChangeableStruct is asked about (LightCompiler.MaybeMutableValueType).
internal sealed class ChangeableStructClassifier : IChangeableStructClassifier
{
    public bool Classify(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.IsValueType &&
            type.StackKind is not (CliValueKind.I4 or CliValueKind.I8 or CliValueKind.F4 or CliValueKind.F8) &&
            type.CoreLibFullName is not ("System.Decimal" or "System.DateTime");
    }
}
