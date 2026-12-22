// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.ModulePlans.ModulePlanFixtures;

namespace NetWasm.Compiler.Wasm.Tests.ModulePlans;

public sealed class FunctionIndexAllocatorTests
{
    private static readonly CliTypeIdentity Delegate = CliTypeIdentity.Named(Assembly, "Test", "Delegate", isValueType: false);

    // From index 20: two definitions, one constructed method, the throw functions, two invokes, two multicasts, one dispatch.
    [Theory]
    [InlineData(false, 24)]
    [InlineData(true, 25)]
    public void TheFunctionsFollowTheImports(bool rethrows, int firstInvoke)
    {
        var (plain, generic, declaration) = (Instance(0x06000030, Delegate, "Invoke"), Instance(0x06000031, Generic, "Invoke"), Instance(0x06000040));
        var imported = ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty.Add(Key(0x06000070), new(3));

        var (indices, end) = new FunctionIndexAllocator().Allocate(
            new(NativeImportPlan.Empty, NativeCallbackPlan.Empty, imported, 20),
            new(Definitions([0x06000002, 0x06000001], "constructed"), rethrows, [plain, generic], [new(declaration, [])]));

        Assert.Equal([(EntryKey, 21), (ConstructorKey, 20)], indices.DirectMethods.Select(static item => (item.Key, item.Value.Value)).OrderBy(static item => item.Key.MetadataToken));
        Assert.Equal([("constructed", 22)], Named(indices.ConstructedMethods));
        Assert.Equal(23, indices.ManagedThrowFunctionIndex.Value);
        Assert.Equal(rethrows ? 24 : null, indices.ManagedRethrowFunctionIndex.Index?.Value);
        Assert.Equal(firstInvoke, indices.GetDelegateInvokeHelper(Delegate.CanonicalName).Value);
        Assert.Equal(firstInvoke + 1, indices.GetDelegateInvokeHelper(Generic.CanonicalName).Value);
        Assert.Equal(firstInvoke + 2, indices.GetDelegateMulticastHelper(Delegate.CanonicalName).Value);
        Assert.Equal(firstInvoke + 3, indices.GetDelegateMulticastHelper(Generic.CanonicalName).Value);
        Assert.Equal([(declaration.CanonicalName, firstInvoke + 4)], Named(indices.SharedVirtualDispatches));
        Assert.Equal([(plain.Definition.Key, firstInvoke)], indices.DelegateInvokeMethods.Select(static item => (item.Key, item.Value.Value)));
        Assert.Equal([(generic.CanonicalName, firstInvoke + 1)], Named(indices.ConstructedDelegateInvokeMethods));
        Assert.Same(imported, indices.ImportedMethods);
        Assert.Equal(firstInvoke + 5, end);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var imports = new FunctionImportPlan(NativeImportPlan.Empty, NativeCallbackPlan.Empty, ImmutableDictionary<EntityKey, WasmFunctionIndex>.Empty, 0);
        Assert.Throws<ArgumentNullException>(() => new FunctionIndexAllocator().Allocate(null!, new(Definitions([]), false, [], [])));
        Assert.Throws<ArgumentNullException>(() => new FunctionIndexAllocator().Allocate(imports, null!));
    }

    private static IEnumerable<(string, int)> Named(ImmutableDictionary<string, WasmFunctionIndex> indices) =>
        indices.Select(static item => (item.Key, item.Value.Value));
}
