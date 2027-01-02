// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // What a program throws, or its own class that derives from it. The end of the last catch deletes the object.
    public class Exception
    {
        private readonly string _message;
        private readonly Exception _innerException;

        // How many throws of the object have not ended (NetWasm.ThrownExceptions).
        internal int Throws;

        public Exception() { }

        public Exception(string message) => _message = message;

        public Exception(string message, Exception innerException)
        {
            _message = message;
            _innerException = innerException;
        }

        public virtual string Message => _message ?? "";

        public Exception InnerException => _innerException;
    }
}
