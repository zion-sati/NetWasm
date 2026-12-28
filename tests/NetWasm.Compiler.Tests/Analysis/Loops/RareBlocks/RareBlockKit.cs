// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks;

// wide = builder.wide; count = builder.count; do { if (count >= argument) { Grow(ref builder); count = builder.count; } next++; }
// while (next < 10); with the builder in local 0, count in 2, next in 3 and wide in 5.
internal static class RareBlockKit
{
    internal static CilMethodBody Loop(
        Func<CilBuilder, CilBuilder>? ahead = null, Func<CilBuilder, CilBuilder>? body = null, Func<CilBuilder, CilBuilder>? step = null,
        Func<CilBuilder, CilBuilder>? test = null, CilOperation closes = CilOperation.BranchIfLessThanSigned, params CilExceptionRegion[] regions) =>
        Body(code =>
        {
            (ahead ?? Ahead)(code).Branch(CilOperation.Branch, "test").Label("start");
            (body ?? Rarely)(code).Label("over");
            (step ?? Step)(code).Label("test");
            return (test ?? Test)(code).Branch(closes, "start").Int(0).Return();
        }, regions);

    internal static CilBuilder Ahead(CilBuilder code) => code.LoadWide().LoadCount();

    internal static CilBuilder Rarely(CilBuilder code) => code.UnlessFull("over").Grow().LoadCount();

    internal static CilBuilder Step(CilBuilder code) => code.Get(3).Int(1).Op(CilOperation.Add).Set(3);

    internal static CilBuilder Test(CilBuilder code) => code.Get(3).Int(10);

    internal static CilBuilder LoadCount(this CilBuilder code) => code.Of(0).Read(Count).Set(2);

    internal static CilBuilder LoadWide(this CilBuilder code) => code.Of(0).Read(Wide).Set(5);

    internal static CilBuilder Grow(this CilBuilder code) => code.Of(0).Call(Grower);

    // if (count < argument) goto label;
    internal static CilBuilder UnlessFull(this CilBuilder code, string label) =>
        code.Get(2).Argument(0).Branch(CilOperation.BranchIfLessThanSigned, label);

    internal static MethodBranchLayout LayoutOf(CilMethodBody body) => new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(body);

    internal static RareBlockOutliner Outliner(bool enabled = true) => RareBlockOutlinerFactory.Create(Graphs, Stacks, new ByRefFixtures.Intrinsics(),
        new ByRefFixtures.Methods(), new SkippableLoopInstructionFinder(new LoopExitFinder()), enabled);
}
