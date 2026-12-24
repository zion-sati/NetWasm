// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal interface IFieldLoadAvailabilityTransfer
{
    // What an instruction leaves available: it kills what it may change, then a read or a store adds the key it makes.
    FieldLoadAvailability Transfer(
        FieldLoadAvailability available, FieldLoadAvailability nothing, FieldLoadEffect effect, int? made);
}
