// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal interface IEnumNumberClassifier
{
    // Whether the type is a number that the runtime knows an enum's TypeCode by (type_shares_number), or an enum of one.
    bool IsEnumNumber(CliTypeIdentity type);
}
