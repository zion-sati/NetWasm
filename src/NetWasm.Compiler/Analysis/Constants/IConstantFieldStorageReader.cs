// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstantFieldStorageReader
{
    // The type a field of this signature holds a constant as: the reference type itself, a primitive, or an enum's
    // underlying primitive; null for any other, as a struct or a pointer.
    ConstantFieldStorage? Read(CliTypeIdentity signature);
}
