// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;

internal interface IPublicationSiteReader
{
    // Null when a safepoint that publishes lies in no block.
    PublicationSites? Read(StructuredMethod method, MethodEmissionContext context);
}
