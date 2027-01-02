// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using Mono.Cecil;
using NetWasm.FastEdits.Rewriting;

namespace NetWasm.FastEdits.Tests.Rewriting;

public sealed class ReferenceMapperTests
{
    // Which arguments a call has on the stack follows from these.
    [Theory]
    [InlineData(MethodCallingConvention.Default, false, false)]
    [InlineData(MethodCallingConvention.VarArg, true, false)]
    [InlineData(MethodCallingConvention.Default, true, true)]
    public void KeepsHowAMethodIsCalled(MethodCallingConvention convention, bool hasThis, bool isExplicit)
    {
        using var module = ModuleDefinition.CreateModule("one", ModuleKind.Dll);
        var method = new MethodReference("Method", module.TypeSystem.Void, module.TypeSystem.Object) { CallingConvention = convention, HasThis = hasThis, ExplicitThis = isExplicit };

        var mapped = new ReferenceMapper(module, FrozenDictionary<string, int>.Empty, FrozenDictionary<string, int>.Empty).Map(method);

        Assert.Equal((convention, hasThis, isExplicit), (mapped.CallingConvention, mapped.HasThis, mapped.ExplicitThis));
    }
}
