// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Ported from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce
// src/libraries/System.Private.CoreLib/src/System/Math.cs.
// NetWasm deviation (pay-for-play): ThrowMinMaxException writes upstream's message by concatenating the
// bounds' ToString(), not through SR.Format, whose composite formatting every program reaching a Clamp
// would otherwise carry. The text is the same: a number formats as ToString() with no format and the
// current culture either way. It is apart from Math.cs because NetWasm.Barebones shares that file and has no text to write.

using System.Diagnostics.CodeAnalysis;

namespace System
{
    public static partial class Math
    {
        [DoesNotReturn]
        internal static void ThrowMinMaxException<T>(T min, T max)
        {
            // '{0}' cannot be greater than {1}.
            throw new ArgumentException("'" + min!.ToString() + "' cannot be greater than " + max!.ToString() + ".");
        }
    }
}
