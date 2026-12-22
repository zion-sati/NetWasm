// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedCallPlannerTests
{
    private readonly List<string> _calls = [];

    private ConstrainedCallPlanner Create(
        MethodInstanceModel? byReference = null,
        ConstrainedCallKind kind = ConstrainedCallKind.Direct,
        IReadOnlyDictionary<ConstrainedCallKind, IConstrainedEditBuilder>? builders = null) =>
        new(
            new Finder(_calls, byReference),
            new Binder(_calls),
            new Classifier(_calls, kind),
            builders ?? Builders());

    private Dictionary<ConstrainedCallKind, IConstrainedEditBuilder> Builders() =>
        Enum.GetValues<ConstrainedCallKind>().ToDictionary(kind => kind, kind => (IConstrainedEditBuilder)new Builder(_calls, kind));

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void AnInheritedToStringBindsToTheByReferenceHelperAndDropsThePrefix(CilOperation operation)
    {
        var helper = Instance(Method(40, 41, "ValueTypeToString", true, 1), Named("RuntimeHelpers"));
        var site = Site(operation: operation);

        var edit = Create(helper).Plan(site);

        Assert.True(edit.DropsPrefix);
        Assert.Equal(CilOperation.Call, edit.Call.Operation);
        Assert.Equal(new CilOperand.MethodInstance(helper), edit.Call.Operand);
        Assert.Null(edit.Boxed);
        Assert.Equal(["find"], _calls);
    }

    [Fact]
    public void AnAddressOfAMethodIsNotAskedForAnInheritedToString()
    {
        var edit = Create(Instance(Method(40, 41), Named("RuntimeHelpers"))).Plan(Site(operation: CilOperation.LoadFunction));

        Assert.Equal(["bind", "classify", "build Direct"], _calls);
        Assert.Equal(new CilOperand.Index((int)ConstrainedCallKind.Direct), edit.Call.Operand);
    }

    [Theory]
    [InlineData(nameof(ConstrainedCallKind.Direct))]
    [InlineData(nameof(ConstrainedCallKind.DefaultInterfaceBox))]
    [InlineData(nameof(ConstrainedCallKind.ReferenceImplementationBox))]
    public void ACallThatIsNoInheritedToStringIsEditedByTheBuilderOfItsKind(string kindName)
    {
        var kind = Enum.Parse<ConstrainedCallKind>(kindName);
        var edit = Create(kind: kind).Plan(Site());

        Assert.Equal(["find", "bind", "classify", $"build {kind}"], _calls);
        Assert.Equal(new CilOperand.Index((int)kind), edit.Call.Operand);
    }

    [Fact]
    public void RejectsAMissingBuilderForAKind()
    {
        var builders = Builders();
        builders.Remove(ConstrainedCallKind.ReferenceImplementationBox);

        var failure = Assert.Throws<ArgumentException>(() => Create(builders: builders));

        Assert.Contains(nameof(ConstrainedCallKind.ReferenceImplementationBox), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var finder = new Finder(_calls, null);
        var binder = new Binder(_calls);
        var classifier = new Classifier(_calls, ConstrainedCallKind.Direct);

        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallPlanner(null!, binder, classifier, Builders()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallPlanner(finder, null!, classifier, Builders()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallPlanner(finder, binder, null!, Builders()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallPlanner(finder, binder, classifier, null!));
    }

    private sealed class Finder(List<string> calls, MethodInstanceModel? found) : IInheritedToStringFinder
    {
        public MethodInstanceModel? Find(ConstrainedCallSite site)
        {
            calls.Add("find");
            return found;
        }
    }

    private sealed class Binder(List<string> calls) : IConstrainedInstanceBinder
    {
        public MethodInstanceModel Bind(ConstrainedCallSite site)
        {
            calls.Add("bind");
            return Instance(site.Implementation, Named("Bound"));
        }
    }

    private sealed class Classifier(List<string> calls, ConstrainedCallKind kind) : IConstrainedCallClassifier
    {
        public ConstrainedCallKind Classify(ResolvedConstrainedCall call)
        {
            calls.Add("classify");
            return kind;
        }
    }

    private sealed class Builder(List<string> calls, ConstrainedCallKind kind) : IConstrainedEditBuilder
    {
        public ConstrainedCallEdit Build(ResolvedConstrainedCall call)
        {
            calls.Add($"build {kind}");
            return new ConstrainedCallEdit(
                false,
                call.Site.Call with { Operation = CilOperation.Nop, Operand = new CilOperand.Index((int)kind) },
                null);
        }
    }
}
