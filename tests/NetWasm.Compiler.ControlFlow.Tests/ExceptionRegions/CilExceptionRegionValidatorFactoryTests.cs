// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.ExceptionRegions;

using static ZoneBodies;

public sealed class CilExceptionRegionValidatorFactoryTests
{
    [Fact]
    public void ComposesTheValidatorOfAMethodsRegions()
    {
        var validator = CilExceptionRegionValidatorFactory.Create();

        validator.Validate(Nops(4, Region(CilExceptionRegionKind.Catch, 0, 2, 2, 2)), 4);
        AssertDiagnostic(() => validator.Validate(Nops(4, Region(CilExceptionRegionKind.Finally, 0, 2, 2, 2)), 4),
            "finally must end with endfinally");
    }
}
