// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.NullChecks;

// A call dereferences its receiver, beneath its arguments: a callvirt checks it, a direct call leaves that to its callee.
// A callvirt that names no instance method (a static one, or one the resolver cannot name) dereferences nothing known.
public sealed class ObjectReferenceAccessesTests
{
    private static readonly AssemblyIdentity Assembly = new("Accesses");
    private static readonly CliTypeIdentity Class = CliTypeIdentity.Named(Assembly, "Accesses", "C", false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    public static TheoryData<string, int?, bool> Calls => new()
    {
        { "callvirt instance", 3, true },
        { "call instance", 3, false },
        { "callvirt static", null, false },
        { "callvirt unresolved", null, false },
    };

    [Theory]
    [MemberData(nameof(Calls))]
    public void ACallDereferencesItsReceiverBeneathItsArguments(string call, int? depth, bool checks)
    {
        var instance = Method("Instance", 0x06000001, isStatic: false);
        var operand = call switch
        {
            "callvirt static" => new CilOperand.MethodInstance(Method("Static", 0x06000002, isStatic: true)),
            "callvirt unresolved" => new CilOperand.Entity(new EntityKey(Assembly, 0x0A000001)),
            _ => (CilOperand)new CilOperand.MethodInstance(instance),
        };
        var operation = call.StartsWith("callvirt", StringComparison.Ordinal) ? CilOperation.CallVirtual : CilOperation.Call;

        var access = new ObjectReferenceAccesses(new Resolver(), new NoIntrinsics()).Of(new CilInstruction(0, 5, operation, operand));

        Assert.Equal((depth, checks), access);
    }

    private static MethodInstanceModel Method(string name, int token, bool isStatic)
    {
        var signature = new MethodSignatureModel(Void, [Int32, Int32]);
        var definition = new MethodDefinitionModel(new EntityKey(Assembly, token), new EntityKey(Assembly, 0x02000001), name,
            isStatic, signature, 1);
        return new MethodInstanceModel(definition, Class, [], signature);
    }

    private sealed class Resolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
