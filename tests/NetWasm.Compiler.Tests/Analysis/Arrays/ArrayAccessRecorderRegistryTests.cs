// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// Each operation resolves to the one recorder that takes it, and any other to none; a second recorder for an
// operation, or a recorder that takes none, fails when the registry is built.
public sealed class ArrayAccessRecorderRegistryTests
{
    [Fact]
    public void AnOperationResolvesToTheRecorderThatTakesIt()
    {
        var elements = new Recorder(CilOperation.LoadArrayElement, CilOperation.StoreArrayElement);
        var fields = new Recorder(CilOperation.LoadField);
        var registry = new ArrayAccessRecorderRegistry([elements, fields]);

        Assert.Same(elements, registry.Resolve(CilOperation.LoadArrayElement));
        Assert.Same(elements, registry.Resolve(CilOperation.StoreArrayElement));
        Assert.Same(fields, registry.Resolve(CilOperation.LoadField));
        Assert.Null(registry.Resolve(CilOperation.Add));
    }

    [Fact]
    public void ASecondRecorderForAnOperationFails()
    {
        var failure = Assert.Throws<InvalidOperationException>(() =>
            new ArrayAccessRecorderRegistry([new Recorder(CilOperation.LoadField), new Recorder(CilOperation.Call, CilOperation.LoadField)]));

        Assert.Equal("CIL operation 'LoadField' has more than one array access recorder.", failure.Message);
    }

    [Fact]
    public void ARecorderThatTakesNoOperationFails()
    {
        Assert.Equal("Recorder records no CIL operation.",
            Assert.Throws<InvalidOperationException>(() => new ArrayAccessRecorderRegistry([new Recorder()])).Message);
        Assert.Throws<InvalidOperationException>(() => new ArrayAccessRecorderRegistry([new Unset()]));
    }

    [Fact]
    public void MissingRecordersFail()
    {
        Assert.Throws<ArgumentNullException>(() => new ArrayAccessRecorderRegistry(null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayAccessRecorderRegistry([null!]));
    }

    private sealed class Recorder(params CilOperation[] operations) : IArrayAccessRecorder
    {
        public ImmutableArray<CilOperation> Operations { get; } = [.. operations];

        public void Record(ArrayAccessSite site, ArrayAccessFacts facts) => throw new NotSupportedException();
    }

    private sealed class Unset : IArrayAccessRecorder
    {
        public ImmutableArray<CilOperation> Operations => default;

        public void Record(ArrayAccessSite site, ArrayAccessFacts facts) => throw new NotSupportedException();
    }
}
