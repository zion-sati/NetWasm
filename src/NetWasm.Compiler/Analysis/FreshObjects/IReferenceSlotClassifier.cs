// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

internal interface IReferenceSlotClassifier
{
    // Whether a load of the slot can stand for a read of a field of this reference type: later analyses take a value's type
    // from the slot's declaration, so it must say as much as the field's type does.
    bool Classify(CilMethodBody body, Slot slot, CliTypeIdentity field);
}
