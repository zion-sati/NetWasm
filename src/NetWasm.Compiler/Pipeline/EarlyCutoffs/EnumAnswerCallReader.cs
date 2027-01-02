// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// What an enum's objects answer is written in place. Only their text has a method of the core library that makes it.
internal sealed class EnumAnswerCallReader(IEnumAnswerReader answers, IRuntimeIntrinsicRegistry intrinsics, IIntrinsicHelperResolver helpers, IInPlaceAnswerCallReader others) : IInPlaceAnswerCallReader
{
    private readonly IEnumAnswerReader _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IIntrinsicHelperResolver _helpers = helpers ?? throw new ArgumentNullException(nameof(helpers));
    private readonly IInPlaceAnswerCallReader _others = others ?? throw new ArgumentNullException(nameof(others));

    public IReadOnlyList<MethodInstanceModel>? Read(DispatchTargetModel answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (_answers.Read(answer.Method, _intrinsics) is not { } intrinsic) return _others.Read(answer);
        return _helpers.Resolve(intrinsic) is { } helper ? [helper] : [];
    }
}
