// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// Replaces a call to a static, parameterless method that returns a string with the string, where the method's body,
// read past the branches the project's feature switches decide, only returns that one constant: an SR member answering
// with its resource key or its text, or, as .NET's own libraries have it, with what their lookup returns for the key: the
// key again, or its text in the library's string table. It runs before the rules that read a constant format, so a
// message format taken from SR reads as the literal it is, as it did when SR held constants. A call that would run its
// type's class constructor at a precise point, to a method marked NoInlining, or to a static virtual method (which
// answers by the type its constrained. prefix names, not by its own default body) stays.
internal sealed class ConstantStringCallRewriter(ICalledMethodResolver calledMethods, IConstantStringMethodReader constants) : IMethodRewriteRule
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IConstantStringMethodReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.Instructions.Any(instruction => Constant(instruction) is not null))
        {
            return body;
        }
        return body with
        {
            Instructions = [.. body.Instructions.Select(instruction => Constant(instruction) is { } value
                ? instruction with { Operation = CilOperation.LoadString, Operand = new CilOperand.UserString(value) }
                : instruction)],
        };
    }

    private string? Constant(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } method ? _constants.Read(method) : null;
}
