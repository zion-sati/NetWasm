// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.KeptPrograms;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptInstructionSelectorTests
{
    private static readonly AssemblyIdentity Assembly = new("Tests");
    private static readonly EntityKey Intrinsic = new(Assembly, 0x06000001);
    private static readonly CliTypeIdentity Type = CliTypeIdentity.Named(Assembly, "", "Type", false);

    private static readonly CliTypeIdentity Marshal = CliTypeIdentity.Named(new("NetWasm.CoreLib"), "System.Runtime.InteropServices", "Marshal", false);

    public static TheoryData<CilOperation, CilOperand, bool> Instructions => new()
    {
        { CilOperation.MaterializeType, new CilOperand.TypeIdentity(Type), true },
        { CilOperation.GetObjectType, new CilOperand.None(), true },
        { CilOperation.CreateReadOnlySpanFromRva, new CilOperand.None(), true },
        { CilOperation.LoadStaticDataElement, new CilOperand.None(), true },
        { CilOperation.NewBoundedRectangularArray, new CilOperand.TypeIdentity(Type), true },
        { CilOperation.Call, new CilOperand.MethodInstance(Method(Intrinsic, "Collect")), true },
        { CilOperation.Call, new CilOperand.MethodInstance(Method(new(Assembly, 0x06000002), "Add")), false },
        { CilOperation.CallVirtual, new CilOperand.MethodInstance(Method(new(Assembly, 0x06000003), "Invoke")), true },
        { CilOperation.LoadFunction, new CilOperand.MethodInstance(Method(new(Assembly, 0x06000003), "Invoke")), true },
        { CilOperation.LoadVirtualFunction, new CilOperand.MethodInstance(Method(new(Assembly, 0x06000004), "Add")), false },
        { CilOperation.Call, new CilOperand.MethodInstance(Method(new(Assembly, 0x06000006), "GetFunctionPointerForDelegate") with { DeclaringType = Marshal }), true },
        // The definition says whether it is a delegate's.
        { CilOperation.Call, new CilOperand.Entity(new(Assembly, 0x06000005)), true },
        { CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.Void), Unmanaged: true), true },
        { CilOperation.CallIndirect, new CilOperand.CallSite(MethodSignatureModel.Create(CliValueKind.Void)), false },
        { CilOperation.LoadString, new CilOperand.UserString("text"), true },
        { CilOperation.Return, new CilOperand.None(), false },
    };

    [Theory]
    [MemberData(nameof(Instructions))]
    public void SelectsWhatTheWholeProgramReads(CilOperation operation, CilOperand operand, bool selected) =>
        Assert.Equal(selected, new KeptInstructionSelector(new Intrinsics()).Selects(new(0, 1, operation, operand)));

    private static MethodInstanceModel Method(EntityKey key, string name)
    {
        var definition = new MethodDefinitionModel(key, new(Assembly, 0x02000001), name, true, MethodSignatureModel.Create(CliValueKind.Void), 0);
        return new(definition, Type, [], definition.Signature);
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.GcWaitForPendingFinalizers;
            return method == Intrinsic;
        }
    }
}
