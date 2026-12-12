// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

public interface IMethodBodyReaderFactory
{
    // lowering: how the runtime async lowering writes the bodies; by default each method alone, with no marked paths.
    IMethodBodyReader Create(MetadataCompilationSnapshot snapshot, RuntimeAsyncLowering? lowering = null);
}
