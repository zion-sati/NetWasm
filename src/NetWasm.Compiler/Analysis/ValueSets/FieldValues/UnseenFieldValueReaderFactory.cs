// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal sealed class UnseenFieldValueReaderFactory(
    IRuntimeWrittenFields written,
    IBuiltWithoutILBaseTypes built,
    IInstanceFieldDefaults defaults) : IUnseenFieldValueReaderFactory
{
    private readonly IRuntimeWrittenFields _written = written ?? throw new ArgumentNullException(nameof(written));
    private readonly IBuiltWithoutILBaseTypes _built = built ?? throw new ArgumentNullException(nameof(built));
    private readonly IInstanceFieldDefaults _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));

    public IUnseenFieldValueReader Create(ReachableProgram program, IReadOnlySet<(CliTypeIdentity Type, bool Statics)> viewed)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(viewed);
        return new UnseenFieldValueReader(
        [
            new RuntimeWrittenFieldRule(_written),
            new ReflectedFieldRule(program.FieldDescriptors.Values.Select(static field => field.Definition.Key).ToHashSet()),
            new ViewedFieldRule(viewed),
            new InitialDataFieldRule(),
            new BuiltTypeFieldRule(_built),
            new EmbeddedFieldRule(_defaults),
        ]);
    }
}
