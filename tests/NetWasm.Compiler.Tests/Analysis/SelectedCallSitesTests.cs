// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A body's selected calls are its call and callvirt instructions whose called method the selector picks, in
// instruction order; they are found once for each body a method has, and again for a new body of the method.
public sealed class SelectedCallSitesTests
{
    private static readonly AssemblyIdentity Assembly = new("System.Private.CoreLib");
    private static readonly MethodDefinitionModel Caller = Method(0x06000001, "Caller");
    private static readonly MethodDefinitionModel Wanted = Method(0x06000002, "Wanted");
    private static readonly MethodDefinitionModel Other = Method(0x06000003, "Other");

    [Fact]
    public void FindsTheSelectedCallsInOrderWithTheirIndices()
    {
        var picked = new List<string>();
        var sites = new SelectedCallSites(new OperandCalls(), method =>
        {
            picked.Add(method.Definition.Name);
            return method.Definition.Name == "Wanted";
        });
        var body = Body(
            (CilOperation.Call, Wanted),
            (CilOperation.NewObject, Wanted),
            (CilOperation.LoadFunction, Wanted),
            (CilOperation.CallVirtual, Other),
            (CilOperation.CallVirtual, Wanted));

        var found = sites.Of("Caller", body);

        Assert.Equal([0, 4], found.Select(call => call.Index));
        Assert.All(found, call => Assert.Same(body.Instructions[call.Index], call.Instruction));
        Assert.All(found, call => Assert.Equal("Wanted", call.Method.Definition.Name));
        // Only call and callvirt are offered to the selector: a newobj or ldftn of a picked method is no call of it.
        Assert.Equal(["Wanted", "Other", "Wanted"], picked);
    }

    [Fact]
    public void ABodyReadAgainIsNotScannedAgainAndANewBodyIs()
    {
        var scans = 0;
        var sites = new SelectedCallSites(new OperandCalls(), method =>
        {
            scans++;
            return method.Definition.Name == "Wanted";
        });
        var body = Body((CilOperation.Call, Wanted));
        var first = sites.Of("Caller", body);

        Assert.Equal(first, sites.Of("Caller", body));
        Assert.Equal(1, scans);

        // Equal as a record but another body object, as a rewrite gives: scanned again.
        var rewritten = body with { MaxStack = body.MaxStack };
        Assert.Single(sites.Of("Caller", rewritten));
        Assert.Equal(2, scans);
        // Another method's body is its own.
        Assert.Empty(sites.Of("Elsewhere", Body((CilOperation.Call, Other))));
        Assert.Equal(3, scans);
    }

    [Fact]
    public void ACallItCannotResolveIsNotSelected()
    {
        var sites = new SelectedCallSites(new OperandCalls(), _ => true);
        var body = new CilMethodBody(Caller, 1, [],
        [
            new(0, 1, CilOperation.Call, new CilOperand.None()),
            new(1, 2, CilOperation.Return, new CilOperand.None()),
        ]);

        Assert.Empty(sites.Of("Caller", body));
    }

    private static MethodDefinitionModel Method(int token, string name) =>
        new(new(Assembly, token), new(Assembly, 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.I4), 0);

    private static MethodInstanceModel Instance(MethodDefinitionModel method) =>
        new(method, CliTypeIdentity.Named(Assembly, "System", "Holder", false), [], method.Signature);

    private static CilMethodBody Body(params (CilOperation Operation, MethodDefinitionModel Target)[] calls) =>
        new(Caller, 2, [],
        [
            .. calls.Select((call, index) =>
                new CilInstruction(index, index + 1, call.Operation, new CilOperand.MethodInstance(Instance(call.Target)))),
            new(calls.Length, calls.Length + 1, CilOperation.Return, new CilOperand.None()),
        ]);

    // Resolves an instruction that names a method instance, as the compiler's resolver does for one.
    private sealed class OperandCalls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }
}
