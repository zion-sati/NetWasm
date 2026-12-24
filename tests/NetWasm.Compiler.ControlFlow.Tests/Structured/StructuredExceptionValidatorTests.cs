// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using static NetWasm.Compiler.ControlFlow.Tests.Structured.StructuredExceptionFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// The checks of a method's exception groups in their order, over fakes of each.
public sealed class StructuredExceptionValidatorTests
{
    private readonly List<string> _calls = [];

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionValidator(null!, new Groups(_calls), new Reachability(_calls)));
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionValidator(new Identities(_calls), null!, new Reachability(_calls)));
        Assert.Throws<ArgumentNullException>(() => new StructuredExceptionValidator(new Identities(_calls), new Groups(_calls), null!));
        Assert.Throws<ArgumentNullException>(() => Validator().Validate(null!));
    }

    [Fact]
    public void TheIdentitiesAreCheckedFirstThenEachGroupThenReachability()
    {
        var method = Method();
        var candidate = With(method, Group(method, id: 0), Group(method, id: 1));

        Validator().Validate(candidate);

        Assert.Equal("identities", _calls[0]);
        Assert.Equal(["group 0", "group 1"], _calls.Skip(1).Take(2).Order(StringComparer.Ordinal));
        Assert.Equal("reachability", _calls[3]);
        Assert.Equal(4, _calls.Count);
    }

    [Fact]
    public void AFailedCheckStopsTheLaterOnes()
    {
        var method = Method();
        var candidate = With(method, Group(method));

        Assert.Throws<InvalidOperationException>(() => Validator(failIdentities: true).Validate(candidate));
        Assert.Equal(["identities"], _calls);

        _calls.Clear();
        Assert.Throws<InvalidOperationException>(() => Validator(failGroups: true).Validate(candidate));
        Assert.Equal(["identities", "group 0"], _calls);
    }

    private StructuredExceptionValidator Validator(bool failIdentities = false, bool failGroups = false) =>
        new(new Identities(_calls) { Fail = failIdentities }, new Groups(_calls) { Fail = failGroups }, new Reachability(_calls));

    private sealed class Identities(List<string> calls) : IStructuredExceptionIdentityValidator
    {
        public bool Fail { get; init; }

        public void Validate(StructuredMethod method)
        {
            calls.Add("identities");
            if (Fail) throw new InvalidOperationException("identities");
        }
    }

    private sealed class Groups(List<string> calls) : IStructuredExceptionGroupValidator
    {
        public bool Fail { get; init; }

        public void Validate(StructuredExceptionGroupId key, StructuredExceptionGroup group, StructuredMethod method)
        {
            calls.Add("group " + key.Value);
            if (Fail) throw new InvalidOperationException("group");
        }
    }

    private sealed class Reachability(List<string> calls) : IStructuredExceptionReachabilityValidator
    {
        public void Validate(StructuredMethod method) => calls.Add("reachability");
    }
}
