// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstantRewriteTestSupport;
using static SoleAllocatedTypeFixtures;

// The GetType calls of a program whose receiver's static type can name the allocated type, found method by method.
public sealed class GetTypeSiteFinderTests
{
    private static readonly CliTypeIdentity First = Named("First");
    private static readonly CliTypeIdentity Second = Named("Second");

    private readonly Receivers _receivers = new();

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new GetTypeSiteFinder(null!, new BranchTargetFinder()));
        Assert.Throws<ArgumentNullException>(() => new GetTypeSiteFinder(_receivers, null!));
        Assert.Throws<ArgumentNullException>(() => new GetTypeSiteFinder(_receivers, new BranchTargetFinder()).Find(null!));
    }

    [Fact]
    public void AProgramWithNoGetTypeHasNoSites()
    {
        var found = new GetTypeSiteFinder(_receivers, new BranchTargetFinder()).Find(Program(Trivial()));

        Assert.Empty(found.Methods);
        Assert.Empty(found.Types);
    }

    // The distinct static types are numbered in the order they are met, and every site names the number of its type.
    [Fact]
    public void EachSiteNamesItsStaticTypesNumberAndATypeIsNumberedOnce()
    {
        var two = Managed(1,
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
            Instruction(4, CilOperation.GetObjectType),
            Instruction(5, CilOperation.Pop),
            Instruction(6, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(7, CilOperation.Return));
        var one = Managed(2,
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Return));
        _receivers.Types[(two.Method.CanonicalName, 0)] = First;
        _receivers.Types[(two.Method.CanonicalName, 3)] = Second;
        _receivers.Types[(one.Method.CanonicalName, 0)] = Second;

        var found = new GetTypeSiteFinder(_receivers, new BranchTargetFinder()).Find(Program(two, one));

        Assert.Equal([First, Second], found.Types);
        var methods = found.Methods.ToDictionary(method => method.Method.Method.CanonicalName);
        Assert.Equal(2, methods.Count);
        Assert.Equal([new GetTypeSite(1, 0), new GetTypeSite(4, 1)], methods[two.Method.CanonicalName].Sites);
        Assert.Equal([new GetTypeSite(1, 1)], methods[one.Method.CanonicalName].Sites);
    }

    [Fact]
    public void ASiteCarriesTheBranchTargetsOfItsMethodAndASiteBranchedToIsLeftOut()
    {
        var method = Managed(1,
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(4, CilOperation.Branch, new CilOperand.BranchTarget(5)),
            Instruction(5, CilOperation.GetObjectType),
            Instruction(6, CilOperation.Pop),
            Instruction(7, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(8, CilOperation.Return));
        _receivers.Types[(method.Method.CanonicalName, 0)] = First;
        _receivers.Types[(method.Method.CanonicalName, 4)] = Second;

        var found = new GetTypeSiteFinder(_receivers, new BranchTargetFinder()).Find(Program(method));

        var only = Assert.Single(found.Methods);
        Assert.Equal([new GetTypeSite(1, 0)], only.Sites);
        Assert.Equal([5], only.Targets.ToArray());
        Assert.Equal([First], found.Types);
    }

    // A site is left out when the receiver's type is unknown, a value type, open over generic parameters, an SZ array or a byref.
    [Theory]
    [InlineData("unknown")]
    [InlineData("value type")]
    [InlineData("open generic")]
    [InlineData("array")]
    [InlineData("byref")]
    public void ASiteWhoseReceiverCannotNameAnAllocatedTypeIsLeftOut(string kind)
    {
        var method = Managed(1,
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Return));
        CliTypeIdentity? type = kind switch
        {
            "value type" => CliTypeIdentity.Named(Assembly, "Fixture", "Value", true),
            "open generic" => CliTypeIdentity.GenericParameter(false, 0),
            "array" => CliTypeIdentity.SzArray(First),
            "byref" => CliTypeIdentity.ManagedByReference(First),
            _ => null,
        };
        if (type is not null) _receivers.Types[(method.Method.CanonicalName, 0)] = type;

        var found = new GetTypeSiteFinder(_receivers, new BranchTargetFinder()).Find(Program(method));

        Assert.Empty(found.Methods);
        Assert.Empty(found.Types);
    }

    // A method both reachable and constructed is read once, and one only constructed is read too.
    [Fact]
    public void AMethodInBothCollectionsIsReadOnceAndAConstructedOnlyMethodIsRead()
    {
        var shared = Managed(1,
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Return));
        var constructed = Managed(2,
            Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(4, CilOperation.Return));
        _receivers.Types[(shared.Method.CanonicalName, 0)] = First;
        _receivers.Types[(constructed.Method.CanonicalName, 0)] = First;
        var program = Program(shared) with
        {
            ConstructedMethods = new[] { shared, constructed }
                .ToDictionary(method => method.Method.CanonicalName, StringComparer.Ordinal).ToProgramDictionary(StringComparer.Ordinal),
        };

        var found = new GetTypeSiteFinder(_receivers, new BranchTargetFinder()).Find(program);

        Assert.Equal(
            [shared.Method.CanonicalName, constructed.Method.CanonicalName],
            found.Methods.Select(method => method.Method.Method.CanonicalName).Order(StringComparer.Ordinal));
        Assert.Equal([First], found.Types);
    }

    private sealed class Receivers : IReceiverStaticTypeReader
    {
        // The static type of the receiver instruction at an offset of a method, by canonical name.
        public Dictionary<(string Method, int Offset), CliTypeIdentity> Types { get; } = [];

        public CliTypeIdentity? Read(MethodInstanceModel method, CilMethodBody body, CilInstruction receiver) =>
            Types.GetValueOrDefault((method.CanonicalName, receiver.Offset));
    }
}
