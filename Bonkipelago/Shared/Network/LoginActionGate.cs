using System;
using System.Collections.Generic;

namespace Bonkipelago
{
    internal sealed class LoginActionGate
    {
        readonly List<Action> _pending = new();
        int _generation;
        bool _active;
        bool _accepted;

        internal void Begin(int generation)
        {
            _generation = generation;
            _active = true;
            _accepted = false;
            _pending.Clear();
        }

        internal void Post(int generation, Action action)
        {
            if (!_active || generation != _generation)
                return;
            if (_accepted)
                action();
            else
                _pending.Add(action);
        }

        internal void Accept(int generation)
        {
            if (!_active || generation != _generation)
                return;
            _accepted = true;
            var pending = _pending.ToArray();
            _pending.Clear();
            foreach (var action in pending)
            {
                if (!_active || generation != _generation)
                    break;
                action();
            }
        }

        internal void Reset()
        {
            _active = false;
            _accepted = false;
            _pending.Clear();
        }
    }
}