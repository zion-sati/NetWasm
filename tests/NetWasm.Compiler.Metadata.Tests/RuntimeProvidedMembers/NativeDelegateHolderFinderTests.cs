// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegateHolderFinderTests
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);

    [Fact]
    public void FindsADelegateAndWhatHoldsOne()
    {
        var delegates = new NamedDelegateTypes();
        var handler = delegates.Add("Handler");
        var source = new NativeStructSource();
        var field = source.Add("Field", [], valueType: false);
        source.Change(field, definition => definition with { IsDelegate = true });
        var holder = source.Add("Holder", [("A", Int32, null), ("H", field, null)]);
        var outer = source.Add("Outer", [("B", Bool, null), ("I", holder, null)]);
        var flag = source.Add("Flag", [("B", Bool, null)]);
        var flags = source.Add("Flags", [("A", Int32, null), ("F", flag, null)]);
        var finder = new NativeDelegateHolderFinder(delegates, new NativeStructLayoutPlannerFactory().Create(source));

        Assert.All([handler, holder, outer, CliTypeIdentity.SzArray(holder), CliTypeIdentity.Modified(holder, Int32, true)],
            type => Assert.True(finder.Finds(type), type.CanonicalName));
        Assert.All([Int32, flags, CliTypeIdentity.SzArray(flags), CliTypeIdentity.Named(NativeStructSource.Assembly, "Native", "Unknown", true),
            CliTypeIdentity.Named(NativeStructSource.Assembly, "Native", "Class", false)], type => Assert.False(finder.Finds(type), type.CanonicalName));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var layouts = new NativeStructLayoutPlannerFactory().Create(new NativeStructSource());

        Assert.Throws<ArgumentNullException>("delegates", () => new NativeDelegateHolderFinder(null!, layouts));
        Assert.Throws<ArgumentNullException>("layouts", () => new NativeDelegateHolderFinder(new NamedDelegateTypes(), null!));
        Assert.Throws<ArgumentNullException>("type", () => new NativeDelegateHolderFinder(new NamedDelegateTypes(), layouts).Finds(null!));
    }
}
