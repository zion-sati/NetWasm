// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

// A loop's needed types are initialized before its header when each has a static field access in a block that strictly
// dominates the header: an access on only one way to the loop, or only inside it, does not count.
public sealed class InitializedLoopFinderTests
{
    private static readonly LoopFixture.Program Program = new();

    [Fact]
    public void AccessBeforeTheLoopInitializesItsType()
    {
        var (method, header) = Method(code => Read(code, LoopFixture.InitializedField).Loop(0, static inner => inner));

        var found = new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program)).Find(method, Needs(header, Key(LoopFixture.InitializedField)));

        Assert.Equal([header], found);
    }

    [Fact]
    public void AccessOnlyInsideTheLoopDoesNot()
    {
        var (method, header) = Method(code => code.Loop(0, static inner => Read(inner, LoopFixture.InitializedField)));

        Assert.Empty(new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program)).Find(method, Needs(header, Key(LoopFixture.InitializedField))));
    }

    [Fact]
    public void AccessOnOneWayToTheLoopDoesNot()
    {
        var (method, header) = Method(code => Read(code.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfFalse, "skip"),
            LoopFixture.InitializedField).Label("skip").Loop(0, static inner => inner));

        Assert.Empty(new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program)).Find(method, Needs(header, Key(LoopFixture.InitializedField))));
    }

    // The header's own access runs at the start of each iteration, not before the loop.
    [Fact]
    public void AccessInTheHeaderItselfDoesNot()
    {
        var (method, header) = Method(code => Read(code.Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, 0)
                .Branch(CilOperation.Branch, "test").Label("start")
                .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
                .Label("test"), LoopFixture.InitializedField)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfLessThanSigned, "start"));

        Assert.Contains(LoopFixture.IndexOf(method.Body, CilOperation.LoadStaticField), method.Indices(header));
        Assert.Empty(new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program)).Find(method, Needs(header, Key(LoopFixture.InitializedField))));
    }

    [Fact]
    public void EveryNeededTypeMustBeInitialized()
    {
        var (method, header) = Method(code => Read(code, LoopFixture.InitializedField).Loop(0, static inner => inner));

        var found = new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program)).Find(method,
            Needs(header, Key(LoopFixture.InitializedField), Key(LoopFixture.PlainField)));

        Assert.Empty(found);
    }

    [Fact]
    public void NoNeedsFindNothing()
    {
        var (method, _) = Method(code => code.Loop(0, static inner => inner));

        Assert.Empty(new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program)).Find(method, new Dictionary<int, IReadOnlySet<(EntityKey, CliTypeIdentity?)>>()));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var (method, header) = Method(code => code.Loop(0, static inner => inner));
        var finder = new InitializedLoopFinder(new StaticFieldAccessClassifier(), new StaticFieldOwnerReader(Program));

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, Needs(header)));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!));
        Assert.Equal("accesses", Assert.Throws<ArgumentNullException>(() =>
            new InitializedLoopFinder(null!, new StaticFieldOwnerReader(Program))).ParamName);
        Assert.Equal("owners", Assert.Throws<ArgumentNullException>(() =>
            new InitializedLoopFinder(new StaticFieldAccessClassifier(), null!)).ParamName);
    }

    private static CilBuilder Read(CilBuilder code, EntityKey field) =>
        code.Op(CilOperation.LoadStaticField, new CilOperand.Entity(field)).Op(CilOperation.Pop);

    private static (EntityKey, CliTypeIdentity?) Key(EntityKey field) => new StaticFieldOwnerReader(Program)
        .Read(new CilInstruction(0, 1, CilOperation.LoadStaticField, new CilOperand.Entity(field))).InitializationKey;

    private static Dictionary<int, IReadOnlySet<(EntityKey, CliTypeIdentity?)>> Needs(int header, params (EntityKey, CliTypeIdentity?)[] keys) =>
        new() { [header] = keys.ToHashSet() };

    private static (LoopMethod Method, int Header) Method(Func<CilBuilder, CilBuilder> write)
    {
        var method = LoopFixture.Method(LoopFixture.Body(write(new CilBuilder()).Op(CilOperation.LoadInt32, 0).Return()));
        return (method, LoopFixture.Loop(method).Header);
    }
}
