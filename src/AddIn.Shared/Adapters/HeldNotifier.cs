using System;
using System.Collections.Generic;

namespace AddIn.Shared.Adapters
{
    /// <summary>
    /// A notifier that keeps every message until it is told who to show it to.
    ///
    /// **For work done under <see cref="ITiaBusy"/>**: TIA's message box is modal, and one opened
    /// while the Add-In still holds exclusive access was the last thing TIA V21 did before it
    /// stopped answering. The work talks to this one, and what it said is shown once
    /// <see cref="ITiaBusy.While"/> has returned.
    /// </summary>
    internal sealed class HeldNotifier : ITiaNotifier
    {
        private readonly List<Action<ITiaNotifier>> _held = new List<Action<ITiaNotifier>>();

        public void Success(string caption, string message) => _held.Add(shown => shown.Success(caption, message));

        public void Info(string caption, string message) => _held.Add(shown => shown.Info(caption, message));

        public void Warning(string caption, string message) => _held.Add(shown => shown.Warning(caption, message));

        public void Error(string caption, string message) => _held.Add(shown => shown.Error(caption, message));

        /// <summary>Shows what was kept, in the order it was said.</summary>
        public void ReleaseTo(ITiaNotifier notifier)
        {
            foreach (Action<ITiaNotifier> show in _held) show(notifier);

            _held.Clear();
        }
    }
}
