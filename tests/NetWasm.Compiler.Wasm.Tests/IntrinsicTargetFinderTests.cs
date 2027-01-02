// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class IntrinsicTargetFinderTests
{
    private static readonly MethodSignatureModel Signature = MethodSignatureModel.Create(CliValueKind.Void);

    // The calls of a method have one array, so its targets are asked once however many there are.
    [Theory]
    [InlineData(2, true)]
    [InlineData(9, false)]
    public void AListIsReadOnce(int intrinsic, bool found)
    {
        var registry = new Registry(intrinsic);
        var finder = new IntrinsicTargetFinder(registry);
        var targets = ImmutableArray.Create(Target(1), Target(2));

        Assert.Equal(found, finder.Find(targets));
        Assert.Equal(found, finder.Find(targets));
        Assert.Equal(2, registry.Asked);
        Assert.Equal(found, finder.Find([Target(1), Target(2)]));
        Assert.Equal(4, registry.Asked);
        Assert.False(finder.Find([]));
    }

    [Fact]
    public void NeedsTheIntrinsics() => Assert.Throws<ArgumentNullException>("intrinsics", () => new IntrinsicTargetFinder(null!));

    private static DispatchTargetModel Target(int token)
    {
        var owner = CliTypeIdentity.Named(new("Library"), "", $"Owner{token}", false);
        return new(owner, new(new(new(new("Library"), 0x06000000 | token), new(new("Library"), 0x02000001), "Run", false, Signature, 1), owner, [], Signature));
    }

    private sealed class Registry(int token) : IRuntimeIntrinsicRegistry
    {
        public int Asked { get; private set; }

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            Asked++;
            intrinsic = default;
            return method.MetadataToken == (0x06000000 | token);
        }
    }
}
