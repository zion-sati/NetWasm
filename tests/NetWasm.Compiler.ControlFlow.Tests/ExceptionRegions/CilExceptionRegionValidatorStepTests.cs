// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.ExceptionRegions;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

public sealed class CilExceptionRegionValidatorStepTests
{
    [Fact]
    public void ChecksABodyWithoutRegionsByItself()
    {
        var steps = new Steps();

        Validator(steps).Validate(Nops(2), 2);

        Assert.Equal(["unprotected"], steps.Log);
    }

    [Fact]
    public void ChecksTheClausesThenWhereRegionsAndAllocationsLieThenTheTransfers()
    {
        var steps = new Steps();

        Validator(steps).Validate(Nops(8, Region(CilExceptionRegionKind.Catch, 0, 2, 2, 2)), 8);

        Assert.Equal(["clauses", "index", "placement", "allocations", "transfers"], steps.Log);
    }

    [Fact]
    public void RejectsMissingStepsAndABodyThatIsNotThere()
    {
        var s = new Steps();
        Assert.Throws<ArgumentNullException>(() => new CilExceptionRegionValidator(null!, s, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new CilExceptionRegionValidator(s, null!, s, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new CilExceptionRegionValidator(s, s, null!, s, s, s));
        Assert.Throws<ArgumentNullException>(() => new CilExceptionRegionValidator(s, s, s, null!, s, s));
        Assert.Throws<ArgumentNullException>(() => new CilExceptionRegionValidator(s, s, s, s, null!, s));
        Assert.Throws<ArgumentNullException>(() => new CilExceptionRegionValidator(s, s, s, s, s, null!));
        Assert.Throws<ArgumentNullException>(() => Validator(s).Validate(null!, 0));
    }

    private static CilExceptionRegionValidator Validator(Steps s) => new(s, s, s, s, s, s);

    private sealed class Steps : IUnprotectedBodyValidator, IExceptionClauseValidator, IExceptionZoneIndexer,
        IExceptionRegionPlacementValidator, ILocalAllocationPlacementValidator, IExceptionTransferValidator
    {
        public List<string> Log { get; } = [];

        public void Validate(CilMethodBody body) => Log.Add("unprotected");

        public void Validate(CilMethodBody body, int methodEnd) => Log.Add("clauses");

        public ExceptionZoneIndex Index(CilMethodBody body)
        {
            Log.Add("index");
            return new FakeZoneIndex();
        }

        void IExceptionRegionPlacementValidator.Validate(CilMethodBody body, ExceptionZoneIndex zones) => Log.Add("placement");

        void ILocalAllocationPlacementValidator.Validate(CilMethodBody body, ExceptionZoneIndex zones) => Log.Add("allocations");

        void IExceptionTransferValidator.Validate(CilMethodBody body, ExceptionZoneIndex zones) => Log.Add("transfers");
    }
}
