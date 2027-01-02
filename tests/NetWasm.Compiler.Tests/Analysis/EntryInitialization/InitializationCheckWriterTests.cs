// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class InitializationCheckWriterTests
{
    [Fact]
    public void ACheckTakesTheFieldsAddressAndDropsIt()
    {
        var access = Access(A);

        Assert.Equal([(CilOperation.LoadStaticFieldAddress, access.Operand), (CilOperation.Pop, new CilOperand.None())],
            new InitializationCheckWriter().Write(access).Select(instruction => (instruction.Operation, instruction.Operand)));
        Assert.Equal(90, new InitializationCheckWriter().Write(access with { SequencePointOffset = 90 })[0].LineOffset);
        Assert.Throws<ArgumentNullException>("access", () => new InitializationCheckWriter().Write(null!));
    }
}
