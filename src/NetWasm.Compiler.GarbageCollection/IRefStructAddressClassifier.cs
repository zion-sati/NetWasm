// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public interface IRefStructAddressClassifier
{
    // Whether a value of the type is the address of a ref struct.
    bool Classify(CliTypeIdentity type);
}
