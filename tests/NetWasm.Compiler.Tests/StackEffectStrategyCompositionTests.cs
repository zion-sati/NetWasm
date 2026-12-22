// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The stack effect contract has two strategies that differ on a call the resolver cannot name: emission's resolves a
// token through the method repository, analysis' counts it unknown. Each is chosen where it is composed: emission's in
// the Wasm module's service collection (WasmModuleServiceCollectionExtensionsTests), analysis' in its factories. The
// compiler's own collection hands out neither, so no consumer it builds receives one it did not name.
public sealed class StackEffectStrategyCompositionTests
{
    [Fact]
    public void TheCompilersServiceCollectionHandsOutNoStrategy() =>
        Assert.DoesNotContain(new ServiceCollection().AddNetWasmCompiler(),
            static service => service.ServiceType == typeof(IStackEffectResolver));
}
