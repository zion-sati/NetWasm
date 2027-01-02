// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IValueFlowEngineFactory
{
    // An engine for one run over the program. The types made without IL are receivers from the start.
    IValueFlowEngine Create(IReceiverFlowProgramView view, TypesUsedWithoutIL withoutIL, IUnseenFieldValueReader unseenFields,
        IMembership<EntityKey> alwaysSet, IMembership<EntityKey> constructed, ValueFlowScope scope);
}
