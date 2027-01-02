// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.KnownArguments;

internal interface IKnownTypeAnswerReader
{
    // What the call at the index decides of the type tests its callee makes on the argument (IArgumentTypeTestFinder): the
    // answers `held` gives, where the caller passes on an argument its own copy has answers for, and those the declared
    // type of the value passed gives. None where it decides no test.
    KnownTypeAnswers? Read(Lazy<TypeFactBody> body, int call, MethodInstanceModel callee, int argument, KnownTypeAnswers? held);
}
