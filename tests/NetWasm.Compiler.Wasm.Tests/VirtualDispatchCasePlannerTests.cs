// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;

namespace NetWasm.Compiler.Wasm.Tests;

// A dispatch emits each target's code once for every run of receiver type ids it serves, so
// targets whose code does not depend on the receiver share a case (issue 222).
public sealed class VirtualDispatchCasePlannerTests
{
    private static readonly AssemblyIdentity Assembly = new("Dispatch.Tests");
    private static readonly CliTypeIdentity Enum = Reference("System", "Enum");
    private static readonly CliTypeIdentity ValueType = Reference("System", "ValueType");
    private static readonly CliTypeIdentity Int32 = Value("System", "Int32");
    private static readonly MethodInstanceModel EnumToInt64 = Method(0x06000001, Enum);
    private static readonly MethodInstanceModel Int32ToInt64 = Method(0x06000002, Int32);
    private static readonly MethodInstanceModel ValueTypeEquals = Method(0x06000003, ValueType);

    // Every enum's IConvertible is Enum's, whose intrinsic tests the enum type itself: one case
    // spans the enums, over ids no receiver of the site has.
    [Fact]
    public void ReceiversSharingCodeAreOneRunAcrossIdsNoReceiverHas()
    {
        int[] ids = [10, 11, 13, 15];
        var enums = ids.Select(id => new DispatchTargetModel(Value("Enums", $"E{id}"), EnumToInt64)).ToArray();
        var int32 = new DispatchTargetModel(Int32, Int32ToInt64);
        ImmutableArray<DispatchTargetModel> receivers = [.. enums, int32];

        var cases = Planner(receivers.Select(target => target.ReceiverType)
            .Zip<CliTypeIdentity, int>([10, 11, 13, 15, 3])).Plan(receivers, receivers, exhaustive: true);

        VirtualDispatchCase[] expected = [new(int32, Numbers.Type(3), Numbers.Type(3)), new(enums[0], Numbers.Type(10), Numbers.Type(15))];
        Assert.Equal(expected, cases);
    }

    // Targets share one case where each runs the same code whatever its receiver: every enum's IConvertible is Enum's
    // intrinsic; Int32's own method needs its own case; no targets share none.
    [Fact]
    public void TargetsShareOneCaseOnlyWhereTheirCodeIsTheSame()
    {
        int[] ids = [10, 11];
        var enums = ids.Select(id => new DispatchTargetModel(Value("Enums", $"E{id}"), EnumToInt64)).ToArray();
        var sharing = new VirtualDispatchCaseSharing(Intrinsic());

        Assert.True(sharing.SharesOneCase([.. enums]));
        Assert.False(sharing.SharesOneCase([.. enums, new DispatchTargetModel(Int32, Int32ToInt64)]));
        Assert.False(sharing.SharesOneCase([]));
        Assert.False(sharing.SharesOneCase(default));
    }

    // Receivers the flow found are not every receiver the site can have: a run spans only consecutive ids, so a missed
    // receiver's id between two of them reaches the fallback, which throws.
    [Fact]
    public void ReceiversTheFlowFoundAreRunsOfConsecutiveIdsOnly()
    {
        int[] ids = [10, 11, 13, 15];
        var enums = ids.Select(id => new DispatchTargetModel(Value("Enums", $"E{id}"), EnumToInt64)).ToArray();
        ImmutableArray<DispatchTargetModel> receivers = [.. enums];

        var cases = Planner(receivers.Select(target => target.ReceiverType).Zip<CliTypeIdentity, int>(ids))
            .Plan(receivers, receivers, exhaustive: false);

        VirtualDispatchCase[] expected = [new(enums[0], Numbers.Type(10), Numbers.Type(11)), new(enums[2], Numbers.Type(13), Numbers.Type(13)), new(enums[3], Numbers.Type(15), Numbers.Type(15))];
        Assert.Equal(expected, cases);
    }

    // A receiver between two of a case's receivers, checked or left to the fallback, needs its
    // own target, so the run ends before it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnotherReceiverBetweenEndsTheRun(bool checkedReceiver)
    {
        var inherited = Method(0x06000004, Reference("Dispatch", "Base"));
        var first = new DispatchTargetModel(Reference("Dispatch", "First"), inherited);
        var between = new DispatchTargetModel(Reference("Dispatch", "Between"), Method(0x06000005, Reference("Dispatch", "Between")));
        var last = new DispatchTargetModel(Reference("Dispatch", "Last"), inherited);
        ImmutableArray<DispatchTargetModel> receivers = [first, between, last];
        var planner = Planner(receivers.Select(target => target.ReceiverType).Zip<CliTypeIdentity, int>([30, 31, 32]));

        var cases = planner.Plan(checkedReceiver ? receivers : [first, last], receivers, exhaustive: true);

        VirtualDispatchCase[] expected = checkedReceiver
            ? [new(first, Numbers.Type(30), Numbers.Type(30)), new(between, Numbers.Type(31), Numbers.Type(31)), new(last, Numbers.Type(32), Numbers.Type(32))]
            : [new(first, Numbers.Type(30), Numbers.Type(30)), new(last, Numbers.Type(32), Numbers.Type(32))];
        Assert.Equal(expected, cases);
    }

    // A value type's Equals and GetHashCode intrinsics read its fields, and a method a value
    // type declares takes its payload address: each receiver keeps its own case.
    [Theory]
    [InlineData(RuntimeIntrinsic.ValueTypeEquals, false)]
    [InlineData(RuntimeIntrinsic.ValueTypeGetHashCode, false)]
    [InlineData(null, true)]
    public void CodeThatDependsOnTheReceiverStaysWithIt(RuntimeIntrinsic? intrinsic, bool declaredOnValueType)
    {
        var method = declaredOnValueType ? Method(0x06000006, Value("Dispatch", "Pair")) : ValueTypeEquals;
        var first = new DispatchTargetModel(Value("Dispatch", "First"), method);
        var second = new DispatchTargetModel(Value("Dispatch", "Second"), method);
        ImmutableArray<DispatchTargetModel> receivers = [first, second];
        var planner = new VirtualDispatchCasePlanner(
            new Layouts(receivers.Select(target => target.ReceiverType).Zip<CliTypeIdentity, int>([20, 21])),
            new Intrinsics(intrinsic is { } value ? new() { [method.Definition.Key] = value } : new()), new ProgramNumberOrderer());

        VirtualDispatchCase[] expected = [new(first, Numbers.Type(20), Numbers.Type(20)), new(second, Numbers.Type(21), Numbers.Type(21))];
        Assert.Equal(expected, planner.Plan(receivers, receivers, exhaustive: true));
    }

    [Fact]
    public void AReceiverListedTwiceIsOneMember()
    {
        var target = new DispatchTargetModel(Value("Enums", "E1"), EnumToInt64);

        var cases = Planner([(target.ReceiverType, 10)]).Plan([target, target], [target, target], exhaustive: true);

        Assert.Equal(new VirtualDispatchCase(target, Numbers.Type(10), Numbers.Type(10)), Assert.Single(cases));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Equal("typeLayouts", Assert.Throws<ArgumentNullException>(() =>
            new VirtualDispatchCasePlanner(null!, new Intrinsics(new()), new ProgramNumberOrderer())).ParamName);
        Assert.Equal("intrinsics", Assert.Throws<ArgumentNullException>(() =>
            new VirtualDispatchCasePlanner(new Layouts([]), null!, new ProgramNumberOrderer())).ParamName);
        Assert.Equal("numbers", Assert.Throws<ArgumentNullException>(() =>
            new VirtualDispatchCasePlanner(new Layouts([]), new Intrinsics(new()), null!)).ParamName);
        Assert.Equal("intrinsics", Assert.Throws<ArgumentNullException>(() =>
            new VirtualDispatchCaseSharing(null!)).ParamName);
    }

    private static VirtualDispatchCasePlanner Planner(IEnumerable<(CliTypeIdentity Type, int Id)> ids) =>
        new(new Layouts(ids), Intrinsic(), new ProgramNumberOrderer());

    private static Intrinsics Intrinsic() => new(new() { [EnumToInt64.Definition.Key] = RuntimeIntrinsic.EnumConvert });

    private static MethodInstanceModel Method(int token, CliTypeIdentity declaringType)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I8);
        var definition = new MethodDefinitionModel(new(Assembly, token), new(Assembly, 0x02000001), "ToInt64", false, signature, 1)
        {
            IsVirtual = true,
        };
        return new(definition, declaringType, [], signature);
    }

    private static CliTypeIdentity Reference(string space, string name) =>
        CliTypeIdentity.Named(Assembly, space, name, isValueType: false);

    private static CliTypeIdentity Value(string space, string name) =>
        CliTypeIdentity.Named(Assembly, space, name, isValueType: true);

    private sealed class Layouts(IEnumerable<(CliTypeIdentity Type, int Id)> ids) : ITypeLayoutProvider
    {
        private readonly Dictionary<CliTypeIdentity, int> _ids = ids.ToDictionary(item => item.Type, item => item.Id);

        public ProgramNumber StringTypeId => throw new NotSupportedException();
        public ProgramNumber TypeTypeId => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(CliTypeIdentity type) => new(_ids[type], 16, []);

        public bool GetObjectLayout(CliTypeIdentity type, out ObjectLayout layout) => throw new NotSupportedException();

        public ObjectLayout GetObjectLayout(EntityKey type) => throw new NotSupportedException();
    }

    private sealed class Intrinsics(Dictionary<EntityKey, RuntimeIntrinsic> intrinsics) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic) =>
            intrinsics.TryGetValue(method, out intrinsic);
    }
}
