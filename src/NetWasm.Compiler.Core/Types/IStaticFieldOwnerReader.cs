// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Types;

public interface IStaticFieldOwnerReader
{
    // The type whose initialization a static field access checks. Throws for an instruction that does not access a
    // static field (IStaticFieldAccessClassifier).
    StaticFieldOwner Read(CilInstruction access);
}
