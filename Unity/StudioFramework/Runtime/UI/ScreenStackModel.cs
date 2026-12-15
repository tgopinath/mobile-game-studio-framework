using System;
using System.Collections.Generic;

namespace Studio.UI
{
    public enum BackOutcome
    {
        /// <summary>The top screen handled back itself (e.g. closed an inner panel).</summary>
        HandledByScreen,
        /// <summary>The top screen was popped.</summary>
        Popped,
        /// <summary>Already at the root; the game decides (e.g. "Quit?" dialog). Never exits silently.</summary>
        AtRoot,
    }

    /// <summary>
    /// Pure navigation model behind <see cref="ScreenNavigator"/>. A stack of screens where a modal sits on
    /// top of the screens beneath it (they stay visible but not interactive) and a full screen hides them.
    /// </summary>
    public sealed class ScreenStackModel
    {
        private readonly List<(string id, bool modal)> _stack = new List<(string, bool)>();

        public int Count => _stack.Count;
        public string Top => _stack.Count > 0 ? _stack[_stack.Count - 1].id : null;
        public bool TopIsModal => _stack.Count > 0 && _stack[_stack.Count - 1].modal;

        public void Push(string id, bool modal)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Screen id is empty.", nameof(id));
            if (Contains(id)) throw new InvalidOperationException($"Screen '{id}' is already open.");
            if (_stack.Count == 0 && modal) throw new InvalidOperationException("The root screen cannot be modal.");
            _stack.Add((id, modal));
        }

        public string Pop()
        {
            if (_stack.Count <= 1) return null; // the root stays
            var top = _stack[_stack.Count - 1].id;
            _stack.RemoveAt(_stack.Count - 1);
            return top;
        }

        /// <summary>Clears the stack and makes <paramref name="id"/> the new root.</summary>
        public void ResetTo(string id)
        {
            _stack.Clear();
            Push(id, false);
        }

        public bool Contains(string id)
        {
            foreach (var e in _stack) if (e.id == id) return true;
            return false;
        }

        /// <summary>Back request: asks the top screen first, then pops unless at the root.</summary>
        public BackOutcome Back(Func<string, bool> screenHandlesBack, out string popped)
        {
            popped = null;
            if (_stack.Count == 0) return BackOutcome.AtRoot;
            if (screenHandlesBack != null && screenHandlesBack(Top)) return BackOutcome.HandledByScreen;
            popped = Pop();
            return popped != null ? BackOutcome.Popped : BackOutcome.AtRoot;
        }

        /// <summary>Screens to draw, bottom to top: the top screen plus anything under a chain of modals.</summary>
        public List<string> Visible()
        {
            var result = new List<string>();
            for (int i = _stack.Count - 1; i >= 0; i--)
            {
                result.Insert(0, _stack[i].id);
                if (!_stack[i].modal) break;
            }
            return result;
        }
    }
}
