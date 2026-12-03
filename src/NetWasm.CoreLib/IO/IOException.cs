// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/IO/IOException.cs

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace System.IO
{
    [Serializable]
    [TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class IOException : SystemException
    {
        public IOException()
            : base(SR.Arg_IOException)
        {
            HResult = HResults.COR_E_IO;
        }

        public IOException(string? message)
            : base(message)
        {
            HResult = HResults.COR_E_IO;
        }

        public IOException(string? message, int hresult)
            : base(message)
        {
            HResult = hresult;
        }

        public IOException(string? message, Exception? innerException)
            : base(message, innerException)
        {
            HResult = HResults.COR_E_IO;
        }

        [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
        [EditorBrowsable(EditorBrowsableState.Never)]
#if NETWASM
        // NetWasm: formatter deserialization is not supported; each exception type's constructor names its type.
        protected IOException(SerializationInfo info, StreamingContext context) =>
            throw new PlatformNotSupportedException("IOException formatter deserialization is not available on this NetWasm platform.");
#else
        protected IOException(SerializationInfo info, StreamingContext context) : base(info, context)
        {
        }
#endif
    }
}
