// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

// Whether a newobj makes an object, which only the allocation temporary holds while the constructor runs. A struct's
// constructor runs on storage in the frame, and a native integer has none.
public interface IConstructedObjectClassifier
{
    bool Classify(CilInstruction construction);
}
