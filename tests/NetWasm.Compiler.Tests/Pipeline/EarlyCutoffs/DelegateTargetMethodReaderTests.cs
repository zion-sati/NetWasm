// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class DelegateTargetMethodReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Lambda = OfAnObject(Method(0x06000002)), Constructed = OfAnObject(Instantiation(0x06000003));
    private static readonly MethodInstanceModel Static = Lambda with { Definition = Lambda.Definition with { IsStatic = true } };
    private static readonly MethodInstanceModel OfAStruct = Lambda with { DeclaringType = CliTypeIdentity.Named(App, "", "Value", true) };

    [Fact]
    public void AMethodOfAnObjectADelegateIsMadeOfIsCalled() =>
        Assert.Equal([new(Item(Lambda), Lambda.Definition), new(Item(Constructed), Constructed.Definition, Constructed)], Read([Lambda, Constructed]));

    // The analysis has the place where the code loads its address too, but no other call.
    [Fact]
    public void SoIsOneWhoseAddressIsLoaded()
    {
        var (loaded, constructed) = (Site(ManagedCallOperation.LoadFunction, Lambda), Site(ManagedCallOperation.LoadFunction, Constructed));

        Assert.Equal([new(Item(loaded), Lambda.Definition), new(Item(constructed), Constructed.Definition, Constructed)], Read([], loaded, constructed,
            Site(ManagedCallOperation.LoadVirtualFunction, Lambda), Site(ManagedCallOperation.Direct, Lambda),
            loaded with { ConstrainedType = Lambda.DeclaringType }, Site(ManagedCallOperation.LoadFunction, Static), Site(ManagedCallOperation.LoadFunction, OfAStruct)));
    }

    // The one may need its type's static constructor first, and the other its object unboxed.
    [Fact]
    public void AStaticMethodAndOneOfAStructAreNot() => Assert.Empty(Read([Static, OfAStruct]));

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new DelegateTargetMethodReader(new ProgramItemHasher());

        Assert.Throws<ArgumentNullException>("hasher", () => new DelegateTargetMethodReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, ValidationTestData.Methods()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, ValidationTestData.Methods()));
        Assert.Throws<ArgumentNullException>("methods", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!));
    }

    private static InputFingerprint Item(MethodInstanceModel method) => new ProgramItemHasher().Hash(ProgramItemKinds.CallableMethods, method.CanonicalName);

    private static InputFingerprint Item(ManagedCallSite site) => new ProgramItemHasher().Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site));

    private static ManagedCallSite Site(ManagedCallOperation operation, MethodInstanceModel target) =>
        new(new(new(Caller.CanonicalName), 3), operation, new(target.CanonicalName), target, null);

    private static MethodInstanceModel OfAnObject(MethodInstanceModel method) => method with
    {
        Definition = method.Definition with { IsStatic = false },
        DeclaringType = CliTypeIdentity.Named(App, "", "Unit", false),
    };

    private static CalledMethod[] Read(MethodInstanceModel[] callable, params ManagedCallSite[] sites)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        return [.. new DelegateTargetMethodReader(new ProgramItemHasher()).Read(
            analysis with { Instructions = analysis.Instructions with { CallableMethods = [.. callable], CallSites = [.. sites] } }, NoSites, ValidationTestData.Methods())];
    }
}
