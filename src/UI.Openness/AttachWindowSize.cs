using System;
using System.Windows;

namespace UI.Openness
{
    /// <summary>
    /// Sizes and places one window while it attaches to TIA Portal: parked small in a corner
    /// while it waits, then grown to the size of whatever it is about to show.
    ///
    /// **Bound to a window rather than inherited**, so a window keeps its own base class and its
    /// own sizes: what is shared is the behaviour (the corner, the one-way growth, the centring),
    /// and the numbers are the window's, passed to <see cref="Grow"/>.
    /// </summary>
    public sealed class AttachWindowSize
    {
        private readonly Window _window;

        private AttachSize _sized = AttachSize.Waiting;

        public AttachWindowSize(Window window)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
        }

        /// <summary>
        /// Puts the waiting window out of the way: the bottom right of the work area, a thumb's
        /// width in.
        ///
        /// **Small was not enough, and the middle of the screen is the one place it must not be.**
        /// TIA Portal asks the engineer to confirm the access in a dialog it centres, so a window
        /// centred at the same moment lands on top of it whatever size it is - and the two then
        /// wait for each other, because TIA answers the attach only once somebody confirms. Out
        /// of the centre it is a notice beside the question rather than over it.
        ///
        /// **It is centred again when it grows**, which is where a window with two panels in it
        /// belongs. The cost is that a waiting window somebody dragged somewhere goes back to the
        /// middle when TIA answers, which is a second of movement against a dialog nobody can see.
        /// </summary>
        public void Corner()
        {
            Rect work = SystemParameters.WorkArea;

            const double Margin = 24;

            _window.Left = work.Right - _window.Width - Margin;
            _window.Top = work.Bottom - _window.Height - Margin;
        }

        /// <summary>
        /// Gives the window the size of what it is about to show, and puts it where that size
        /// belongs.
        ///
        /// **Leaving the corner means centring**, because the corner was never a position
        /// somebody chose - it is where <see cref="Corner"/> parks the window so TIA's own
        /// dialog is not covered. Growing from there would leave a window with two panels in it
        /// hanging off the bottom right of the screen.
        ///
        /// **Every later growth keeps the centre it has**, so a window the operator has moved
        /// stays where they put it.
        ///
        /// The minimums travel with it. They are what a window may be dragged down to, and the
        /// one it opens at is smaller than anything the panels can be read in.
        /// </summary>
        public void Grow(AttachSize wanted, double width, double height, double leastWidth, double leastHeight)
        {
            // Attached is the last word: the panels are the window, and a chooser that came back
            // afterwards would otherwise shrink it around them.
            if (_sized == wanted || _sized == AttachSize.Attached) return;

            bool parked = _sized == AttachSize.Waiting;

            _sized = wanted;

            double x = _window.Left + _window.ActualWidth / 2;
            double y = _window.Top + _window.ActualHeight / 2;

            _window.MinWidth = leastWidth;
            _window.MinHeight = leastHeight;
            _window.Width = width;
            _window.Height = height;

            Rect work = SystemParameters.WorkArea;

            if (parked || double.IsNaN(x) || double.IsNaN(y))
            {
                _window.Left = work.Left + (work.Width - width) / 2;
                _window.Top = work.Top + (work.Height - height) / 2;
                return;
            }

            _window.Left = Inside(x - width / 2, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenWidth, width);
            _window.Top = Inside(y - height / 2, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenHeight, height);
        }

        private static double Inside(double wanted, double start, double length, double size)
        {
            double last = start + length - size;

            if (wanted < start) return start;

            return wanted > last ? Math.Max(start, last) : wanted;
        }
    }
}
