// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IFoldedFieldReadFinder
{
    // The field of the first load a full compile folds, given the fields it found written; null where it folds none.
    FieldDefinitionModel? Find(
        ImmutableArray<CilInstruction> instructions,
        ImmutableHashSet<EntityKey> writtenFields,
        InstantiationFieldWrites instanceWrites);
}
