// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class StructComparisonReacherTests
{
    private static readonly CliTypeIdentity Value = CliTypeIdentity.Named(ExpansionFixtures.Assembly, "Test", "Value", isValueType: true);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(ExpansionFixtures.Assembly, "Test", "Other", isValueType: true);

    private readonly ExpansionSession _closure = new();
    private readonly Comparisons _comparisons = new();
    private readonly MethodInstanceModel _equals;
    private readonly MethodInstanceModel _hash;
    private readonly MethodInstanceModel _text;

    public StructComparisonReacherTests()
    {
        var (_, owner) = _closure.World.Define("System.ValueType", 0, "Equals", "GetHashCode", "ToString");
        (_equals, _hash, _text) = (ExpansionFixtures.Instance("Equals", owner, 0x06000001),
            ExpansionFixtures.Instance("GetHashCode", owner, 0x06000002), ExpansionFixtures.Instance("ToString", owner, 0x06000003));
        _comparisons.Asking = ExpansionFixtures.Instance("FieldEquals", owner, 0x06000004);
        _comparisons.Hashing = ExpansionFixtures.Instance("FieldHashCode", owner, 0x06000005);
    }

    // No body names the call, so the method takes any arguments (ReachabilityLedger.GeneratedCallees).
    [Fact]
    public void ReachesTheMethodsThatAskAStructsFields()
    {
        Reach(_equals, Value);

        Assert.Equal([_comparisons.Asking], _closure.Ledger.Pending);
        Assert.Equal([_comparisons.Asking.CanonicalName], _closure.Ledger.GeneratedCallees);

        Reach(_hash, Value);

        Assert.Equal([_comparisons.Asking, _comparisons.Hashing], _closure.Ledger.Pending);
    }

    [Fact]
    public void PlansAStructOnceForEachMethod()
    {
        Reach(_equals, Value);
        Reach(_equals, Value);
        Reach(_equals, Other);
        Reach(_hash, Value);

        Assert.Equal([(Value, StructComparison.Equality), (Other, StructComparison.Equality), (Value, StructComparison.HashCode)],
            _comparisons.Planned);
    }

    [Fact]
    public void AnyOtherMethodReachesNothing()
    {
        Reach(_text, Value);
        Reach(_comparisons.Asking, Value);

        Assert.Empty(_comparisons.Planned);
        Assert.Empty(_closure.Ledger.Pending);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var reacher = Reacher();
        Assert.Throws<ArgumentNullException>(() => reacher.Reach(null!, _equals, Value));
        Assert.Throws<ArgumentNullException>(() => reacher.Reach(_closure.Session, null!, Value));
        Assert.Throws<ArgumentNullException>(() => reacher.Reach(_closure.Session, _equals, null!));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonReacher(null!, _comparisons, _comparisons));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonReacher(new Intrinsics(), null!, _comparisons));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonReacher(new Intrinsics(), _comparisons, null!));
    }

    private void Reach(MethodInstanceModel method, CliTypeIdentity receiver) => Reacher().Reach(_closure.Session, method, receiver);

    private StructComparisonReacher Reacher() => new(new Intrinsics(), _comparisons, _comparisons);

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = method.MetadataToken switch
            {
                0x06000001 => RuntimeIntrinsic.ValueTypeEquals,
                0x06000002 => RuntimeIntrinsic.ValueTypeGetHashCode,
                _ => RuntimeIntrinsic.StringLength,
            };
            return method.MetadataToken <= 0x06000003;
        }
    }

    // One field that answers for itself and one that is asked.
    private sealed class Comparisons : IStructComparisonPlanner, IStructFieldMethodResolver
    {
        public MethodInstanceModel Asking { get; set; } = null!;

        public MethodInstanceModel Hashing { get; set; } = null!;

        public List<(CliTypeIdentity, StructComparison)> Planned { get; } = [];

        public ImmutableArray<ComparedStructField> Plan(CliTypeIdentity type, StructComparison comparison)
        {
            Planned.Add((type, comparison));
            return [new([], type, FieldAnswer.Value), new([], type, FieldAnswer.OwnMethod)];
        }

        public MethodInstanceModel Resolve(ComparedStructField field, StructComparison comparison)
        {
            Assert.Equal(FieldAnswer.OwnMethod, field.Answer);
            return comparison == StructComparison.Equality ? Asking : Hashing;
        }
    }
}
