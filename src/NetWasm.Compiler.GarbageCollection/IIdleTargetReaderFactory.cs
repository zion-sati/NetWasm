// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection;

public interface IIdleTargetReaderFactory
{
    IIdleTargetReader Create(ITypeRepository types, IMethodRepository methods, IEntryLookup<string, DispatchCallSiteModel> dispatchCallSites,
        bool severalMayCollect);
}
