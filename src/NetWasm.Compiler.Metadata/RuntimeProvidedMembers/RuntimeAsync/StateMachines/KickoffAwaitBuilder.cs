// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Metadata.RuntimeProvidedMembers.CilBodyElements;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

// `task.ConfigureAwait(false)`, a value task through a temporary for its address.
internal sealed class KickoffAwaitBuilder(Func<IRuntimeAsyncMemberResolver> members, ICilBodyLayout layout) : IKickoffAwaitBuilder
{
    private readonly Func<IRuntimeAsyncMemberResolver> _members = members ?? throw new ArgumentNullException(nameof(members));
    private readonly ICilBodyLayout _layout = layout ?? throw new ArgumentNullException(nameof(layout));

    public CilMethodBody Build(MethodInstanceModel kickoff, CilMethodBody kickoffBody)
    {
        ArgumentNullException.ThrowIfNull(kickoff);
        ArgumentNullException.ThrowIfNull(kickoffBody);
        var members = _members();
        var reading = CilBodyDrafts.Read(kickoffBody);
        var task = kickoff.Signature.ReturnSignatureType;
        var configure = members.Resolve(new RuntimeAsyncMember.ConfigureAwait(task));
        var await = Call(members.Resolve(new RuntimeAsyncMember.AsyncHelpersForAwaited("Await",
            configure.Signature.ReturnSignatureType)));
        var temporary = task.IsValueType ? new CilBodyLocal(task) : null;
        var elements = new List<CilBodyElement>(reading.Draft.Elements.Length + 5);
        foreach (var element in reading.Draft.Elements)
        {
            if (element is CilBodyElement.Instruction { Operation: CilOperation.Return })
            {
                if (temporary is not null)
                {
                    elements.Add(Store(temporary));
                    elements.Add(Address(temporary));
                }
                elements.Add(Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
                elements.Add(Op(temporary is null ? CilOperation.CallVirtual : CilOperation.Call,
                    new CilOperand.MethodInstance(configure)));
                elements.Add(await with { Source = element.Source });
            }
            elements.Add(element);
        }
        return _layout.Lay(reading.Draft with
        {
            Locals = temporary is null ? reading.Draft.Locals : [.. reading.Draft.Locals, temporary],
            Elements = [.. elements],
        }, kickoff, kickoffBody.MaxStack + 2);
    }
}
