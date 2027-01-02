// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;
using NetWasm.Compiler.Metadata.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.Tests.UnsafeAccessors;

public sealed class AccessorTypeNameReaderTests
{
    // Each part of a name is a type, a namespace or an assembly.
    [Fact]
    public void EveryPartOfANameCounts() => Assert.Equal(
        ["Test", "Outer", "Inner`1", "Argument", "App"],
        Read(null, "Test.Outer+Inner`1[[Test.Argument, App]]&, App").Select(static member =>
        {
            Assert.Equal(MemberLookupKind.Type, member.Kind);
            return member.Name;
        }));

    [Fact]
    public void AnAccessorThatNamesNoTypeAsksForNone()
    {
        Assert.Empty(Read(null, null));
        Assert.Empty(new AccessorTypeNameReader().Read(new(1, "Old", true, false)));
    }

    [Fact]
    public void NeedsAnAccessor() => Assert.Throws<ArgumentNullException>("accessor", () => new AccessorTypeNameReader().Read(null!));

    private static AskedMember[] Read(params string?[] names) => [.. new AccessorTypeNameReader().Read(new(1, "Old", true, false, new([.. names])))];
}
