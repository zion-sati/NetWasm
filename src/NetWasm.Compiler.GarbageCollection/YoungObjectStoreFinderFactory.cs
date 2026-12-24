// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.GarbageCollection.YoungObjects;

namespace NetWasm.Compiler.GarbageCollection;

// The finder composed of its actors.
public sealed class YoungObjectStoreFinderFactory : IYoungObjectStoreFinderFactory
{
    public IYoungObjectStoreFinder Create()
    {
        var resetter = new YoungStackResetter();
        return new YoungObjectStoreFinder(
            new ExposedLocalFinder(),
            new YoungThisBlockFinder(),
            new YoungStoreProver(),
            new YoungInstructionFollower(new YoungStackSynchronizer(resetter)),
            new YoungStackAger(),
            resetter);
    }
}
