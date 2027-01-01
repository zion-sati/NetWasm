// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class TypeCaseReaderTests
{
    private static readonly MethodInstanceModel A = TypeCaseFixtures.Instance(20, "A"), B = TypeCaseFixtures.Instance(21, "B");

    // A method is there once for each reason, however often its code has it, and an instantiation is encoded.
    [Fact]
    public void TheMethodsAreGroupedByWhatTheirCasesAreFor()
    {
        var (first, second) = (TypeCaseFixtures.Body(CilOperation.Call, 1), TypeCaseFixtures.Body(CilOperation.Call, 2));
        var instance = TypeCaseFixtures.Body(CilOperation.Call, TypeCaseFixtures.Instance(3) with { MethodArguments = [CliTypeIdentity.Named(new("Library"), "", "Given", false)] });
        ManagedMethodBody[] methods = [second, instance, first];
        var reader = new TypeCaseReader([
            new Finder(new(UnitTypeCaseReason.StaticConstructors, null, first.Method), new(UnitTypeCaseReason.StaticConstructors, null, first.Method), new(UnitTypeCaseReason.StaticConstructors, null, instance.Method)),
            new Finder(new(UnitTypeCaseReason.VirtualCall, B, second.Method), new(UnitTypeCaseReason.VirtualCall, A, second.Method), new(UnitTypeCaseReason.SharedVirtualCall, B, null), new(UnitTypeCaseReason.VirtualCall, A, first.Method))]);

        var cases = reader.Read(methods, TypeCaseFixtures.Sites(), TypeCaseFixtures.NoIntrinsics);

        Assert.Equal([UnitTypeCaseReason.SharedVirtualCall, UnitTypeCaseReason.VirtualCall, UnitTypeCaseReason.VirtualCall, UnitTypeCaseReason.StaticConstructors], cases.Select(static found => found.Reason));
        Assert.Equal([B.Definition.Key, A.Definition.Key, B.Definition.Key, null], cases.Select(static found => found.Declaration?.Definition));
        Assert.Equal(UnitDeclarationCodec.Of(B), cases[0].Declaration);
        Assert.Empty(cases[0].Methods);
        cases = cases[1..];
        Assert.Equal([first.Method.Definition.Key, second.Method.Definition.Key], cases[0].Methods.Select(static method => method.Definition));
        Assert.Equal([second.Method.Definition.Key], cases[1].Methods.Select(static method => method.Definition));
        Assert.Equal([first.Method.Definition.Key, instance.Method.Definition.Key], cases[2].Methods.Select(static method => method.Definition));
        Assert.Empty(cases[2].Methods[0].Encoding);
        Assert.Equal(UnitMethodInstanceCodec.Encode(instance.Method).Encoding, cases[2].Methods[1].Encoding);
        Assert.Throws<ArgumentNullException>("finders", () => new TypeCaseReader(null!));
        Assert.Throws<ArgumentNullException>("methods", () => reader.Read(null!, TypeCaseFixtures.Sites(), TypeCaseFixtures.NoIntrinsics));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(methods, null!, TypeCaseFixtures.NoIntrinsics));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(methods, TypeCaseFixtures.Sites(), null!));
    }

    // An edit of one enum asks for the code that names that one.
    [Fact]
    public void EachEnumThatCodeNamesHasACaseOfItsOwn()
    {
        var (first, second) = (TypeCaseFixtures.Body(CilOperation.Call, 1), TypeCaseFixtures.Body(CilOperation.Call, 2));
        EntityKey near = new(new("App"), 0x02000003), far = new(new("App"), 0x02000004), other = new(new("Library"), 0x02000003);
        TypeCase Named(ManagedMethodBody method, EntityKey type) => new(UnitTypeCaseReason.NamedEnumText, null, method.Method) { Enum = type };

        var cases = new TypeCaseReader([new Finder(Named(first, other), Named(second, far), Named(first, near), Named(second, near), Named(first, near))])
            .Read([first, second], TypeCaseFixtures.Sites(), TypeCaseFixtures.NoIntrinsics);

        Assert.Equal([near, far, other], cases.Select(static found => found.Enum));
        Assert.Equal([2, 1, 1], cases.Select(static found => found.Methods.Length));
    }

    private sealed class Finder(params TypeCase[] found) : ITypeCaseFinder
    {
        public IEnumerable<TypeCase> Find(IReadOnlyList<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, ProgramMetadataServices metadata) => found;
    }
}
