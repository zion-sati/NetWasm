// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.StaticData;

public interface IStaticDataAllocator
{
    // The address of the data. Every address of a program's static data comes from here.
    int Allocate(StaticDataKey key, int size, int alignment);
}
