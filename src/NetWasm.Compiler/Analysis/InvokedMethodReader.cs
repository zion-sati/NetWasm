// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class InvokedMethodReader : IInvokedMethodReader
{
    public IEnumerable<MethodInstanceModel> Read(ReachableProgram program)
    {
        foreach (var binding in program.DelegateBindings) yield return binding.Target;
        foreach (var plan in program.MemberExecution.Methods.Values)
        {
            yield return plan.Descriptor;
            foreach (var target in plan.Targets) yield return target.Method;
        }
        if (program.MemberExecution.DelegateInvocation is { } invocation)
        {
            foreach (var method in invocation.Methods.Values) yield return method;
        }
    }
}
