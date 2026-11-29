using System;

namespace Bonkipelago
{
    internal static class Log
    {
        public static bool isDebug;
        private static Action<string> _msg;
        private static Action<string> _warning;
        private static Action<string> _error;

        public static void Initialize(Action<string> msg, Action<string> warning, Action<string> error)
        {
            _msg = msg;
            _warning = warning;
            _error = error;
        }

        public static void Msg(string message)
        {
            if (isDebug)
                _msg?.Invoke(message);
        }

        public static void Warning(string message)
        {
            _warning?.Invoke(message);
        }

        public static void Error(string message)
        {
            _error?.Invoke(message);
        }
    }
}