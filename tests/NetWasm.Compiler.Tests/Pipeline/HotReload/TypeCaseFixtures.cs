// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

// A library's method, its body and the calls the program has planned for it.
internal static class TypeCaseFixtures
{
    public static ProgramMetadataServices NoIntrinsics { get; } = With(NoRuntimeIntrinsics.Instance);

    public static ProgramMetadataServices With(IRuntimeIntrinsicRegistry intrinsics) => EditedMethodFixtures.Metadata(intrinsics: intrinsics);

    private static readonly MethodSignatureModel Signature = MethodSignatureModel.Create(CliValueKind.Void);

    public static readonly MethodInstanceModel Declaration = Instance(9, "Answer");

    public static MethodInstanceModel Instance(int token, string name = "Run") => new(new(new(new("Library"), 0x06000000 | token),
        new(new("Library"), 0x02000001), name, false, Signature, 1), CliTypeIdentity.Named(new("Library"), "", "Owner", false), [], Signature);

    // One instruction at offset 0 and a return.
    public static ManagedMethodBody Body(CilOperation operation, int token = 1) => Body(operation, Instance(token));

    public static ManagedMethodBody Body(CilOperation operation, MethodInstanceModel method) =>
        ValidationTestData.ManagedMethodBody([new(0, 1, operation, new CilOperand.Entity(Declaration.Definition.Key)), new(1, 1, CilOperation.Return, new CilOperand.None())],
            method.Definition, method);

    public static ImmutableDictionary<string, DispatchCallSiteModel> Sites(params DispatchCallSiteModel[] sites) => sites.ToImmutableDictionary(static site => site.Key);

    public static DispatchCallSiteModel Site(ManagedMethodBody method) => new(method.Method.CanonicalName, 0, Declaration, []) { OpenReceivers = true };
}
