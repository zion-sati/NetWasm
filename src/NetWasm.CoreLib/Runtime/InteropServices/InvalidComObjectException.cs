// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/InteropServices/InvalidComObjectException.cs

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System.Runtime.InteropServices
{
    /// <summary>
    /// The exception thrown when an invalid COM object is used. This happens
    /// when a the __ComObject type is used directly without having a backing
    /// class factory.
    /// </summary>
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class InvalidComObjectException : SystemException
    {
        public InvalidComObjectException()
            : base(SR.Arg_InvalidComObjectException)
        {
            HResult = HResults.COR_E_INVALIDCOMOBJECT;
        }

        public InvalidComObjectException(string? message)
            : base(message ?? SR.Arg_InvalidComObjectException)
        {
            HResult = HResults.COR_E_INVALIDCOMOBJECT;
        }

        public InvalidComObjectException(string? message, Exception? inner)
            : base(message ?? SR.Arg_InvalidComObjectException, inner)
        {
            HResult = HResults.COR_E_INVALIDCOMOBJECT;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected InvalidComObjectException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("InvalidComObjectException formatter deserialization is not available on this NetWasm platform.");
#else
        protected InvalidComObjectException(SerializationInfo info, StreamingContext context)
            : base(info, context)
        {
        }
#endif
    }
}
