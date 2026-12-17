// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NetWasm.Compiler.Diagnostics;

// A place in a method's structured code: the members and indexes from its body to it (Body.Regions[2].WhenTrue). Each
// place is one segment after its parent's, so a walk costs a node per place however deep the code nests, and a path
// is spelled out only when it is read, once.
internal sealed class StructuredBlockOwnershipPath
{
    private readonly StructuredBlockOwnershipPath? _parent;
    private readonly string _member;
    private readonly int _index;
    private string? _text;

    private StructuredBlockOwnershipPath(StructuredBlockOwnershipPath? parent, string member, int index)
    {
        _parent = parent;
        _member = member;
        _index = index;
    }

    internal static StructuredBlockOwnershipPath Root(string member) => new(null, member, -1);

    internal StructuredBlockOwnershipPath Member(string member) => new(this, member, -1);

    internal StructuredBlockOwnershipPath At(string collection, int index) => new(this, collection, index);

    public override string ToString()
    {
        if (_text is { } text)
        {
            return text;
        }
        // Spelled from the nearest place already spelled, without recursion.
        var unspelled = new Stack<StructuredBlockOwnershipPath>();
        var place = this;
        while (place is { _text: null })
        {
            unspelled.Push(place);
            place = place._parent;
        }
        var builder = new StringBuilder(place?._text);
        while (unspelled.TryPop(out var next))
        {
            if (next._parent is not null)
            {
                builder.Append('.');
            }
            builder.Append(next._member);
            if (next._index >= 0)
            {
                builder.Append('[').Append(next._index.ToString(CultureInfo.InvariantCulture)).Append(']');
            }
        }
        return _text = builder.ToString();
    }
}
